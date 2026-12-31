# 复制本文件为 deploy.local.ps1 并改成你自己的运行目录。
# 只有在 build-all.ps1 显式加 -Deploy 时，才会按此表把 exe 复制过去；默认只编译、不复制。
# deploy.local.ps1 已在 .gitignore 中，不会被提交（路径属于个人环境）。

$DeployMap = @{
    arcane = 'C:\Users\你\Desktop\奥法循环验证'
    fire   = 'C:\Users\你\Desktop\火法循环验证'
    frost  = 'C:\Users\你\Desktop\冰法循环验证'
}
