# OpenTODO

用 AwAUI、Fluent UI 和 .NET 10 开发的桌面待办与邮件客户端。默认中文，在设置右上角切换 English 或简体中文。桌面端和独立的 ASP.NET Core 服务端都启用了 NativeAOT。Cloudflare 版是运行在 Workers 上的 JavaScript 和 D1。

## 桌面交互

待办和邮件共用顶部搜索栏、左侧应用栏和操作工具栏。使用左侧图标切换待办与邮件可保留当前清单和未提交的任务输入。标题栏可折叠侧栏。网格按列展示日期和星标，列表以卡片显示。点击日期列即可直接保存修改。新建时可提前选择截止日期、提醒和重复规则，按 Enter 连续添加，只有圆圈图标从输入框直线落入列表，文字直接显示，边框从左向右绘制。侧栏选中标记随页面切换移动。Microsoft To Do 导入成功后显示清单和任务数量，统计包括本次合并的已有记录。月历以周一为首日，提供今天、明天、下周一快捷入口。计划内视图新任务默认今天到期。完成状态立即写入本地，过渡结束后归入已完成分组。系统报告偏好减少动态效果时跳过动画。

界面使用 AwAUI 0.4.2 原生 Fluent 控件，标题栏适配自 AwA.FluentUI 的 FluentTitleBar，动效时长来自其 Motion.cs。构建无需本地组件库路径。

## 开始使用

Windows 直接启动 `artifacts/windows/OpenTODO.exe`。Linux 解压 `artifacts/OpenTODO-linux-x64.tar.gz` 后运行 `./client/OpenTODO`，需要图形桌面和支持中文的系统字体。macOS 见下方原生构建。首次打开进入本地模式，无需服务器。

1. 进入「我的一天」，输入任务并按 Enter。圆圈切换完成状态，星标切换重要性。建议从其他未完成任务中选取，日期切换后，前一天的任务仍保存在原清单。
2. 选择任务标题编辑日期、步骤、重复规则、提醒、附件和备注。日期、标题、分配和备注需要「保存更改」。提醒使用本地时间，运行中每五秒检查一次。退出应用后不会唤醒机器。若系统不提供通知，应用内仍有通知条。
3. 在「新建清单」填写分组名称。自定义清单标题右上角的更多菜单可改名、共享或撤销访问。在同一端点注册的用户之间共享，分配时填共享成员账号。删除后可在「设置 → 最近删除」恢复。
4. 「设置 → 云同步」可填写完整端点（含协议和端口）。公网端点使用 HTTPS，回环地址允许 HTTP。端点首位注册用户自动成为管理员。用户名支持 2–100 个 ASCII 字母、数字和 @._+-，默认密码最短 10 位。首位管理员在开放公网访问前先行注册，随后按需关闭注册。
5. 访客和各个远程账号使用独立数据。登录不会自动上传访客清单。在设置里选择「复制本地清单到云端」执行一次性复制，已复制的清单会跳过。退出登录回到本地工作区。重启后需要重新登录，授权信息仅保存在进程内。

## 开启同步服务

任选一种后端。两个后端使用一致的 HTTP 协议，账号及数据库单独管理。服务端是可选的，任务存储与邮箱授权相互独立。

### .NET 10 / EF Core

Windows 启动 `artifacts/server/OpenTODO.Server.exe`，确保同目录有 `e_sqlite3.dll`。Linux 运行 `./server/OpenTODO.Server`，保留同目录的 `libe_sqlite3.so`。默认监听 `http://127.0.0.1:5080`，在当前工作目录创建 `opentodo.db`。首次启动从内嵌的 `Worker/schema.sql` 初始化表和索引。

以下为 PowerShell 示例。使用 PostgreSQL 时，事先创建空数据库及具备建表权限的用户，通过部署环境注入密码。

```powershell
# 使用自定义 SQLite 路径，确保目录存在
$env:ConnectionStrings__Sqlite = 'Data Source=C:\data\opentodo.db'
# 可选，配置后优先使用 PostgreSQL
$env:ConnectionStrings__Postgres = "Host=localhost;Database=opentodo;Username=todo;Password=$env:TODO_DB_PASSWORD"
./artifacts/server/OpenTODO.Server.exe --urls http://127.0.0.1:5080
```

对外服务请在可信反向代理上终止 TLS，并在代理层限制登录尝试。服务端内置按来源 IP 限流。共用反向代理的用户可能共享该配额。修改监听端口后客户端也要更新端点。

两套后端都支持配置站点名称、开放注册、用户数量、密码长度、会话有效期、允许新共享、禁用和启用用户、撤销会话。禁用共享不会自动取消已有授权，清单所有者可逐个撤销。.NET 版还提供管理员升降级、账号后缀限制、登录和管理操作审计（客户端显示最近 100 条）。账号后缀只约束用户名，未核验邮箱归属。没有集成企业单点登录、MFA 或目录同步。

### Cloudflare Workers / D1

在 Worker 目录使用 Wrangler 4。以下命令会使用你选择的 Cloudflare 账户创建资源，仓库内没有预设生产账号或密钥。

```sh
cd Worker
npx wrangler@4 login
npx wrangler@4 d1 create opentodo
# 将 wrangler.toml 中全零的 database_id 替换成返回的数据库 ID，保留 binding = "DB"
npx wrangler@4 d1 execute opentodo --remote --file=schema.sql
npx wrangler@4 deploy
```

在客户端填写返回的 HTTPS 地址。建议在 Cloudflare 配置登录及注册限流，检查 Workers CPU 和 D1 用量限制。本地测试可改用以下命令，不需要远程数据库。

```sh
cd Worker
npx wrangler@4 d1 execute opentodo --local --file=schema.sql
npx wrangler@4 dev --local --port 8787
```

### 同步与隐私

- 每次拉取有权访问的清单及版本，只传输有变化的清单。写入使用版本比较。遇到 409 重试同步，会按任务 ID 合并不同任务，针对同一任务保留修改时间较晚的整个版本，时间相同以服务器为准。请保持设备时钟准确。被撤销访问的清单在下次同步后从本地移除。
- 单清单序列化后上限 1,500,000 字节。任务单附件上限 512 KiB，附件存入清单，重复任务会复制附件。超限请先移除附件或拆分清单。删除使用逻辑标记，保留恢复记录，回收站数据也占用空间。
- 数据文件位于系统 LocalApplicationData 下的 OpenTODO 目录，或由 `OPENTODO_HOME` 指向的目录。客户端使用 JSON 临时文件替换写入。不要同时运行两个指向同一目录的实例。
- 任务、附件及转为待办的邮件摘录会以可读形式保存在本地和所选同步服务。没有端到端加密。共享成员可以读写整个清单及其恢复记录。请使用可信端点，并保护、备份数据库和用户目录。

## 微软与邮件

1. 在「设置 → 微软账户」点击「使用微软账户登录」。应用会打开系统浏览器，选择账号并同意授权，浏览器提示后返回 OpenTODO。应用已内置公开的客户端 ID，无需用户注册应用、填写 ID 或提供机密。如果本机浏览器回调不可用，可选「使用设备码」。企业用户的组织可能要求管理员批准。
2. 微软登录成功后直接进入收件箱。点击邮箱左栏的「导入待办」可导入当前微软账号的清单。微软身份用于 Graph，自建同步账号仍然独立。默认使用授权码及 PKCE，临时监听本机随机端口，五分钟后超时。维护独立发行版时，在 Microsoft Entra 选择「移动和桌面应用程序」，登记 `http://localhost` 并在 `Client/BrowserLogin.cs` 替换 ApplicationId。备用设备码需要开启公共客户端流。两种方式都动态请求委托范围 `User.Read Tasks.Read Mail.ReadWrite Mail.Send offline_access`。不要将客户端机密打包进桌面应用。
3. 导入按清单与任务 ID 去重，支持分页、标题、备注、重要性、完成状态、步骤、截止日期、部分提醒与简单重复。再次导入会进行合并，未实现回写微软、删除跟踪、原始任务附件迁移或复杂重复规则完整映射。建议先在本地模式试导入。
4. 其他邮箱在「邮箱」输入地址、应用授权码、IMAP 和 SMTP 地址。示例为 `imap.example.com:993` 和 `smtp.example.com:465`，IMAP 143 或 SMTP 587 使用 STARTTLS。需服务商允许 IMAP/SMTP 密码或应用密码认证。没有其他服务商专属 OAuth。支持在同一次运行中添加多个 Microsoft 或 IMAP 账号。点击左侧邮箱地址切换，草稿和附件按账号隔离。每个账号保留一份本地草稿，断开或退出程序后清除。
5. 客户端可分页查看收件箱、已发送、草稿、存档、垃圾邮件和已删除邮件（IMAP 需要对应文件夹），搜索和筛选仅作用于当前页。可以移至存档、已删除或收件箱，查看正文、标记已读、加旗、回复、写邮件和转为待办。邮件旗标与「转为待办」是两个操作。发信支持一个 2 MiB 以内附件，下载最多五个、单个 5 MiB 以内的普通文件。IMAP 已发送文件夹需要服务器支持相应标记或 Sent 文件夹，SMTP 是否存入已发送取决于服务商。

参考 [微软设备授权协议](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-device-code)、[Graph 任务](https://learn.microsoft.com/en-us/graph/api/todotasklist-list-tasks?view=graph-rest-1.0)、[Graph 发信](https://learn.microsoft.com/en-us/graph/api/user-sendmail?view=graph-rest-1.0) 和 [D1](https://developers.cloudflare.com/d1/)。

## 开发与发布

安装 .NET 10 SDK 和目标系统 NativeAOT 工具链。Windows 使用 Visual Studio C++ 桌面工具，Ubuntu 使用 clang 与 zlib 开发包，macOS 使用 Xcode 命令行工具。请在目标操作系统上构建，跨系统发布使用 `.github/workflows/native.yml`。macOS 应用包使用本地临时签名，对外分发前仍需开发者签名与公证。

```sh
dotnet build
dotnet test
dotnet run --project Desktop -- --devtools
dotnet run --project Server
# 在对应操作系统上运行，按需替换为 linux-x64、osx-arm64 或 osx-x64
pwsh ./publish.ps1 -Rid win-x64
```

- `Core` 负责不可变任务模型、同步协议与源生成序列化。`Client` 是纯 C# AwAUI + Fluent 组件与邮件连接器。`Desktop` 是桌面宿主。
- `Server` 使用 Minimal API 和 EF Core，预生成了两种数据库的模型，使用参数化 SQL 处理同步和授权查询。调试版 OpenAPI 位于 `/openapi/v1.json`，示例见 `Server/Server.http`。更改模型后须更新 SQL 和两份编译模型，现有数据库升级需要单独的增量迁移。EF Core 的 [NativeAOT 支持仍属实验性](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries)，发布有裁剪和 AOT 警告，上线前应按目标环境回归和备份。
- `node Tests/integration.mjs artifacts/server/OpenTODO.Server.exe` 会启动一次性 SQLite 后端并运行双客户端同步用例。直接执行 `dotnet test` 且未设置 `OPENTODO_TEST_URL` 时，该网络用例跳过其主体。
- `node Tests/contract.mjs http://127.0.0.1:8787` 仅用于空的临时服务。它会注册账号、读写清单、修改策略并关闭注册。禁止针对真实数据库运行。可对任一后端执行这套测试。
- 本项目为独立实现，尚未覆盖 Microsoft To Do 的所有行为，特别是实时协同、任意自定义周期、拖动排序、完整通知后台服务及微软双向同步。






