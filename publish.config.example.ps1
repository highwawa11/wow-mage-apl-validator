# 复制本文件为 publish.config.local.ps1，填入你自己的 GitHub token（该文件已被 .gitignore 排除）
#
# 生成 token：GitHub → 右上头像 → Settings → Developer settings
#             → Personal access tokens → Tokens (classic) → Generate new token
#             勾选 repo 与 workflow 两个权限，有效期按需
# 把生成的 ghp_ 开头字符串填到下面，保存即可，之后 auto-publish.ps1 才能自动发 Release。

$GitHubOwner = 'highwawa11'
$GitHubRepo  = 'wow-mage-apl-validator'
$GitHubToken = ''
