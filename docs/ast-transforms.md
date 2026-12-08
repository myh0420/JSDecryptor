# AST 死代码消除、未使用变量删除与变量重命名

## 1. 为什么用 AST

正则级清理无法可靠区分：

- 字符串/注释里的 `if(false)`；
- 对象键 `{a: 1}`、属性访问 `obj.a` 和变量 `a`；
- `return` 之后但位于嵌套函数里的代码；
- `var` 提升和 `function` 声明提升。

因此这两类变换放在 AST 层做。项目使用 `Acornima` 解析，但 **Acornima 1.9.3 没有代码生成器**，不能把修改后的 AST 直接打印回 JavaScript。实现方式是按 `Node.Start / Node.End` 从原文切片：只替换/删除确定安全的区间，其余文本保持原样。

实现文件：

- `JSDecryptor/Deobfuscation/AstDeadCodeRemover.cs`（`internal`）
- `JSDecryptor/Deobfuscation/AstUnusedVariableRemover.cs`（`internal`）
- `JSDecryptor/Deobfuscation/AstConstantPropagator.cs`（`internal`）
- `JSDecryptor/Deobfuscation/AstArrayLiteralInliner.cs`（`internal`）
- `JSDecryptor/Deobfuscation/AstFunctionUnwrapper.cs`（`internal`）
- `JSDecryptor/Deobfuscation/AstVariableRenamer.cs`（`internal`）

两者都在 `AdvancedDeobfuscator` 中调用，配置项为 `DeobfuscationConfig.EnableDeadCodeRemoval` 和 `EnableNameRestoration`。

## 2. AST 死代码消除

### 2.1 常量条件折叠

支持的条件：

- `if (true)` / `if (false)`；
- `if (1)` / `if (0)` 等数字字面量；
- `if (!0)` / `if (!1)`；
- 逗号表达式，取最后一个表达式判断。

处理方式：

- 保留实际执行的分支，删除另一个分支；
- 保留分支是块语句时保留花括号，例如 `if(false){a();}else{b();}` → `{b();}`；
- 没有保留分支时用空语句 `;` 占位，避免产生非法的 `if(x)` 结构；
- 被删除的分支文本中出现 `var/let/const/function/class` 时放弃，避免改变声明提升；
- 保留分支本身是 `FunctionDeclaration` 或 `ClassDeclaration` 时放弃。

### 2.2 不可达尾部删除

在 `Program`、`BlockStatement`、`FunctionBody` 的语句列表中：

1. 找到第一条 `return` / `throw` / `break` / `continue`；
2. 它之后的所有语句必须是 `ExpressionStatement`、`EmptyStatement` 或 `DebuggerStatement`；
3. 才删除这段尾部。

只要尾部出现变量声明、函数/类声明、`if`、`try` 等结构，就整段保留，避免影响提升、标签或控制流。

示例：

```javascript
function f() {
    return 1;
    console.log("dead");
    x = 2;
}
```

→

```javascript
function f() {
    return 1;
}
```

### 2.3 未使用变量删除

正则版本无法区分函数作用域、字符串内容和初始化副作用，因此删除逻辑已迁移到 `AstUnusedVariableRemover`。只有同时满足以下条件才删除整条声明：

1. 声明位于函数内部；高级反混淆默认不动顶层 `var`，基础反混淆显式传 `includeGlobalScope` 时只处理顶层 `var`，`let/const` 仍保留；
2. 一条声明只有一个声明符，且名字是普通标识符；
3. 初始化器是字面量，或 `!` / `+` / `-` / `~` 作用于字面量；
4. 该名字在全文中只声明一次；
5. 除声明处外没有任何标识符引用（包括嵌套函数里的捕获）；属性名 `obj.x`、对象键 `{x: 1}`、标签 `x:` 不算引用，模板字符串 `${x}` 算引用；
6. 全文不含 `eval` / `with` / `new Function`，也不含 `class`。

删除后重新解析，失败则整体回滚。`var x = foo();` 这类有副作用的初始化不会被删除。

基础反混淆也已改用该实现（`includeGlobalScope: true`），替换掉按文本统计引用的旧正则。旧实现会把模板字符串整体当成字符串，`var x=1; console.log(\`${x}\`)` 里的 `x` 不算使用，声明会被误删；现在 `${...}` 里的标识符按 AST 引用计数，属性名、对象键和标签名仍然不算引用。

### 2.4 常量传播

`AstConstantPropagator` 只替换函数内、单声明符、字面量初始化的变量，且必须同时满足：

1. 该名字全文只声明一次；
2. 从未出现在赋值左侧、`++` / `--` 或 `for-in` / `for-of` 的写入位置；
3. 每一次引用都在声明语句之后；
4. 每一次词法出现都能对应普通标识符节点（属性名、对象键、标签不参与替换）；
5. 不含 `eval` / `with` / `new Function` / `class` / 模块语法。

顶层变量不传播，因为可能被其它脚本或全局对象观察。替换后重新解析，失败整体回滚。

### 2.5 数组字面量内联

`AstArrayLiteralInliner` 处理形如 `var a = ['x','y']; a[1]` 的数组混淆。只有同时满足以下条件才替换：

1. 单声明符，初始化是纯字面量数组；
2. 该名字全文只声明一次；
3. 每一次引用都是 `a[数字]`，且下标在数组范围内；
4. 数组本身及其元素没有赋值、`++` / `--`、`delete`，也没有作为整体传递；
5. 不含 `eval` / `with` / `new Function` / `class`。

替换后如果数组不再被引用，删除声明语句；解析失败整体回滚。

### 2.6 零参函数解包

`AstFunctionUnwrapper` 只展开同时满足以下条件的函数声明：

1. 零参数、非 `async`、非 generator；
2. 函数体不含 `return` / `throw` / 声明 / `this` / `arguments` / `yield` / `await`；
3. 全文只声明一次；
4. 除声明处外，每一次出现都是零实参调用 `f()`，没有把函数当值传递；
5. 不存在递归调用；
6. 不含 `eval` / `with` / `new Function` / `class`。

替换规则：

- 函数体只有一条表达式语句：调用替换为 `(expr)`；
- 函数体为空：语句位置替换为 `;`，表达式位置替换为 `undefined`；
- 多条语句：只有调用本身是整条表达式语句时才替换为 `{ ... }` 块；
- 全部调用替换完成后删除函数声明，解析失败整体回滚。

### 2.7 三元表达式折叠

条件为布尔常量（含 `!0` / `!1`）时：

- `true ? a : b` → `a`；
- `false ? a : b` → `b`。

只替换整个条件表达式区间，不触碰字符串和注释；结果交给管道末尾的 `JsAstValidator` 统一校验。

### 2.8 eval 字面量内联

只展开同时满足以下条件的直接 `eval`：

- 调用者是标识符 `eval`，唯一实参是字符串字面量；
- 调用本身是 Program、函数体、代码块或 `switch case` 里的整条表达式语句；
- 字符串内容能独立解析成脚本；
- 内容里没有声明、指令序言、`eval` / `with` / `new Function`。

展开后把整个表达式语句替换为字符串里的源码，并在末尾补换行，避免内容以行注释结尾时吞掉后续代码。

保留的场景包括：`if (x) eval('a();b();')`（展开会让第二条语句脱离条件）、`var x = eval('1+2')`（表达式位置）、`window.eval(...)` / `this.eval(...)`（间接调用，作用域不同）、`eval(payload)`（非字面量）。该阶段允许字符串字面量减少，因为被执行的源码本来就要从字符串变成语句；语法校验仍然保留。

### 2.9 空块与空语句删除

只删除 Program、函数体、代码块、switch case 语句列表里的空块 `{}` 和空语句 `;`：

- 空对象字面量 `var o = {}` 是表达式，不受影响；
- `while (x);`、`if (x) {} else {}`、`l:;` 这类控制流或标签的子语句保留，删掉会让后续语句变成新的循环体/分支体；
- 空函数体 `function f() {}` 保留。

旧正则 `\{\s*\}` 会把 `var o = {}` 改成 `var o = ;`，随后整个死代码阶段被语法护栏跳过；迁移后空对象不再导致该阶段失效。

### 2.10 RegExp 构造内联

`new RegExp("pattern", "flags")` 与 `RegExp("pattern", "flags")` 在模式和 flags 都是字符串字面量时转成正则字面量：

- 模式里未转义的 `/` 补成 `\/`，已有奇数个反斜杠的 `/` 保持原样；
- 空模式写成 `(?:)`，避免生成 `//` 被当成注释；
- 换行、回车、U+2028 / U+2029 转成对应转义；
- flags 只接受 `dgimsuvy`，重复或非法字符时保留原构造；
- 动态模式、动态 flags 保留；
- 代码里存在本地声明或参数 `RegExp` 时整体跳过，避免把被遮蔽的构造函数当内建对象。

旧正则只去掉引号并把 `\\` 还原成 `\`，模式含 `/` 时会生成 `/a/b/` 这种非法字面量，基础反混淆随后被末尾语法校验退回原文；迁移后不再因单个模式让整段结果回滚。

### 2.11 字符串转义还原

`AstStringEscapeDecoder` 只处理字符串字面量内部的 `\xHH`、`\uHHHH` 和八进制 `\OOO`：

- 按顺序扫描反斜杠，`\\\x41` 会解析成字面反斜杠加 `A`，不会因为负向后视漏掉；
- 引号、反斜杠、反引号、控制字符、U+2028/U+2029、代理项保留原转义；
- 正则字面量、注释不进入修改范围；
- 模板字符串整段保留：把 `` `\x24{x}` `` 里的 `\x24` 还原成 `$` 会拼出 `${`，语义从字面量变成插值；
- 修改后重新解析，失败整体回滚。

旧实现用正则扫全文，会改注释，连续反斜杠也会误判；迁移后只改 AST 能确认的字符串字面量。

### 2.12 回滚与多轮

- 折叠和尾部删除分开执行，每轮重新解析；
- 最多 3 轮，直到不再变化；
- 每轮修改后都用 `JsAstValidator.IsValid` 重新解析；失败则整体回滚为调用前的原文；
- 原文含 `eval(`、`with(`、`new Function(` 时直接跳过，因为动态作用域可以按名字访问变量。

## 3. AST 变量重命名

### 3.1 只改什么

只重命名**函数内部**的短名 `var`：

- 不碰全局变量（可能被 `window.a`、内联事件、其他脚本引用）；
- 不碰 `let` / `const`（块级作用域，需要更细的作用域分析）；
- 不碰函数参数；
- 名字长度最多 2 个字符；
- 必须有初始化表达式，且能推断语义。

### 3.2 必须同时满足的条件

1. **唯一声明**：所属函数作用域内该名字只声明一次；
2. **无遮蔽**：任何嵌套函数/块都没有同名声明；
3. **出现位置干净**：函数体内每一次该名字的词法出现都能对应到普通标识符节点；
   - 不能是 `obj.a` 的属性名；
   - 不能是 `{a: 1}` 的键；
   - 不能是 `{a}` 简写属性；
   - 不能是 `a:` 标签；
4. **新名字不冲突**：整段脚本的标识符集合中没有该名字，且不是保留字；
5. **能推断语义**：见下表，推断不出就不改；
6. **结果可解析**：改完重新解析，失败整体回滚。

### 3.3 名称推断

| 初始化表达式 | 新名字 |
| --- | --- |
| 字符串字面量 | `text` |
| 布尔字面量 | `flag` |
| 数字字面量 | `number` |
| 数组字面量 | `items` |
| 对象字面量 | `options` |
| `getElementById` / `querySelector` / `createElement` | `element` |
| `XMLHttpRequest` | `xhr` |
| `JSON.parse` | `data` |
| `localStorage` / `sessionStorage` | `storage` |
| 以 `fetch(` 开头 | `response` |

新名字已被占用时追加 `_2`、`_3`，例如 `text_2`。

### 3.4 直接跳过的场景

- 脚本含 `eval(`、`with(`、`new Function(`；
- 含 `import` / `export` 模块语法；
- 含 `class` / `class expression`；
- 含 `import.meta` / `new.target`；
- 出现名为 `eval` 的标识符；
- 初始化表达式无法推断语义。

旧版在 AST 改名后还有一层正则兜底，会把参数和所有同名文本一起改成 `var0` / `func0`：

- 对象简写 `function f(a){return {a};}` 会变成 `{var0}`，对象形状被改变；
- 生成的名字不检查是否已被占用，可能和现有 `var0` 冲突。

该兜底已删除，变量名还原只保留 AST 路径；参数、`let/const` 等 AST 不处理的绑定保持原样。

### 3.5 示例

```javascript
function calc() {
    var a = document.getElementById("out");
    a.textContent = "ok";
    return a;
}
```

→

```javascript
function calc() {
    var element = document.getElementById("out");
    element.textContent = "ok";
    return element;
}
```

而下面这些不会被改：

```javascript
// 属性名，不是变量引用
function f(){ var a = 1; obj.a = 2; return a; }

// 对象键
function f(){ var a = 1; var o = { a: 2 }; return a + o.a; }

// 嵌套参数遮蔽
function f(){ var a = 1; function g(a){ return a; } return a + g(2); }

// 全局变量
var a = 1; console.log(a);
```

## 4. 与正则变换的关系

`AdvancedDeobfuscator` 中的顺序：

1. 正则级 `RemoveDeadCode`；
2. AST 级 `AstDeadCodeRemover.Remove`；
3. 变量名还原阶段：先 `AstVariableRenamer.Rename`，再 `RestoreMeaningfulNames` 作为兜底；
4. 最终统一做括号/引号平衡检查和 AST 解析校验，失败整体回滚。

先 AST 后正则的原因是：AST 能推断出 `element`、`text` 这类语义名，正则只能生成 `var0`、`arg1` 这类占位名。让 AST 先处理，避免有意义的短名被正则先改掉。

## 5. 已知边界

- 只处理 `var`，不处理 `let/const`、参数、解构绑定、类字段；
- 不做完整的控制流/数据流分析，因此采用“宁可不改”的保守策略；
- 不生成新代码，只能对原文区间做删除或替换；
- 不是压缩器/混淆器，不负责变量名最短化；
- 遇到 `eval`/`with` 等动态作用域直接放弃，不尝试证明安全；
- 常量折叠只覆盖布尔、数字、逻辑非和逗号表达式，不执行任意表达式求值。

## 6. 测试覆盖

`JSDecryptor.Tests/AstTransformTests.cs` 覆盖：

- `if(false/true/!0/!1)` 折叠，以及无花括号 `if` 的空语句占位；
- `return` 后不可达表达式删除；
- 被删分支含声明、尾部含声明时保持原样；
- `eval` / `with` / 语法错误时回滚；
- `document.getElementById` → `element`、字符串 → `text`；
- 属性访问、对象键、嵌套遮蔽、全局变量、`eval` 场景跳过；
- 新名字冲突时生成 `text_2`；
- `AdvancedDeobfuscator` 中死代码消除和变量重命名的集成路径。
