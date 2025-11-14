# 这是啥

一个用于处理Unity AssetBundle文件的命令行工具，从UABEA项目中提取并重构。

主要是为了解决Maimai DX没有批量处理ab包的烦恼。

#### 导入PNG替换并重新打包

generate-both - 批量生成
```bash
AssetBundleCLI --replace-texture <原始bundle> <要替换的texture> <输出目录> --id [数字ID]
```

### 暴力搓法还望见谅