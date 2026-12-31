# 复制本文件为 deploy.local.ps1 并改成你自己的运行目录，build-all.ps1 检测到它会自动复制 exe 过去。
# deploy.local.ps1 已在 .gitignore 中，不会被提交（路径属于个人环境）。

$Deploy = @{
    arcane = 'C:\Users\你\Desktop\奥法循环验证'
    fire   = 'C:\Users\你\Desktop\火法循环验证'
    frost  = 'C:\Users\你\Desktop\冰法循环验证'
}
