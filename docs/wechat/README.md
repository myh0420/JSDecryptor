# 公众号发布说明

## 标题

**主标题：** 把混淆的 JavaScript 一层层拆开：一个 .NET 8 反混淆工作台的设计笔记

备选：



* 不靠正则硬删：我如何把混淆的 JavaScript 拆开

* 从一行密文到可读代码：JSDecryptor 的设计笔记

## 摘要

从加密、压缩到 AST 还原，一条能重复、能验证、能收尾的脚本分析链路。

## 系列版

长文已拆成 4 篇系列推文，统一头图和文末关注图，建议每周发一篇：

`series/README.md`

## 封面



* 分享封面（2.35:1）：`assets/00-wechat-cover.png`

* 正文头图（16:9）：`assets/01-cover.png`

## 正文配图上传顺序



1. `assets/01-cover.png` — 头图

2. `assets/02-pipeline.png` — 五段处理链

3. `assets/05-terminal.png` — 真实运行输出

4. `assets/03-before-after.png` — AST 前后对比

5. `assets/04-architecture.png` — 三层门面

6. `assets/06-quality.png` — 162 个用例

7. `assets/07-follow.png` — 文末关注提示图

## 文件



* `JSDecryptor-公众号长文.html`：**微信兼容版**。浏览器打开后点右上角 “复制正文”，再粘贴到公众号编辑器；只使用基础内联样式，避开 flex / 绝对定位。

* `JSDecryptor-公众号长文-精排预览.html`：精排预览稿，视觉效果更完整，适合在浏览器阅读，不建议直接复制到公众号。

* `JSDecryptor-公众号长文.md`：纯文字源稿，方便改标题、删减段落。

* `visuals/`：配图的 HTML 源文件，改文案后可重新截图。

## 说明



* 正文约 2500 字，按 6—8 分钟阅读设计。

* 图片中的代码为等价简化示意；终端图为项目真实运行输出。

* 公众号编辑器通常不会接收本地图片。复制正文后，请在原图片位置重新上传 `assets/` 中的图片。

* 如果粘贴后仍有个别背景色或间距丢失，通常是编辑器过滤了该属性；文字层级和阅读顺序不受影响。