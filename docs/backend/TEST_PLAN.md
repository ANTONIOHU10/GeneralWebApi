# GeneralWebApi 测试计划与策略

本文档描述 Backend 两个测试项目（UnitTests / IntegrationTests）的测试类别、工具与实施计划。

---

## 1. 测试项目概览

| 项目                               | 用途                                                      | 主要工具                                                                        |
| ---------------------------------- | --------------------------------------------------------- | ------------------------------------------------------------------------------- |
| **GeneralWebApi.UnitTests**        | 单元测试：业务逻辑、Handler、Service 等，依赖用 Mock 隔离 | xUnit, Moq, FluentAssertions, Coverlet                                          |
| **GeneralWebApi.IntegrationTests** | 集成测试：API 端点、数据库、外部服务等真实依赖            | xUnit, FluentAssertions, Coverlet, (可选) WebApplicationFactory, Testcontainers |

---

## 2. 测试类别与要求

### 2.1 单元测试（GeneralWebApi.UnitTests）

- **业务正确性**
  - 覆盖 Application 层：Handlers、Validators、Mapping、领域规则。
  - 覆盖 Domain 层：实体行为、值对象、领域服务。
  - 断言：使用 FluentAssertions，保证边界条件、异常路径、空值处理均有用例。
- **Mock 使用**
  - 外部依赖（IEmployeeService、IRepository、IEmailService 等）一律用 **Moq** 替代。
  - 只测当前类行为，不依赖真实 DB/HTTP/文件系统。
  - 约定：Mock 行为用 `Setup` 明确，调用用 `Verify` 校验次数与参数。
- **代码覆盖率**
  - 使用 **Coverlet** 收集覆盖率；目标：核心业务（Application/Domain）**≥ 70%**，关键路径尽量 **≥ 80%**。
  - 命令行示例：
    ```bash
    dotnet test GeneralWebApi.UnitTests.csproj --collect:"XPlat Code Coverage"
    ```
  - 报告可配合 ReportGenerator 生成 HTML（可选，后续在 CI 中配置）。

### 2.2 集成测试（GeneralWebApi.IntegrationTests）

- **API 与流程正确性**
  - 使用 **Microsoft.AspNetCore.Mvc.Testing** + **WebApplicationFactory&lt;T&gt;** 启动内存宿主，对 HTTP 端点做端到端请求。
  - 覆盖：认证/授权、路由、模型绑定、返回码、响应体结构。
- **数据与外部依赖**
  - 数据库：优先使用 **Testcontainers**（如 Testcontainers.SqlServer）或内存库（如 SQLite / EF InMemory），避免依赖共享测试库。
  - 外部 HTTP：可 Mock 或使用 WireMock 等；避免调用真实第三方。
- **性能/效率测试（可选）**
  - 对关键 API 做简单负载或耗时断言（例如：单请求 &lt; 200ms）。
  - 若需正式压测，可单独建 Benchmark/负载项目或使用 NBomber、k6 等，本仓库内可先在 IntegrationTests 中做少量“效率断言”占位。

### 2.3 代码覆盖率（两个项目）

- **工具**：Coverlet（已通过 TestPackages.props 统一版本）。
- **范围**：UnitTests 必跑覆盖率；IntegrationTests 可按需开启（通常只作参考）。
- **目标**：
  - UnitTests：整体 ≥ 70%，Application/Domain 关键类 ≥ 80%。
  - IntegrationTests：覆盖率不作为硬性指标，重点保证关键 API 与流程有用例。

### 2.4 Mock 与测试数据

- **Mock**：仅在 UnitTests 使用 Moq；IntegrationTests 尽量真实依赖（或 Testcontainers），必要时再对部分服务做 Mock。
- **测试数据**：建议集中维护（如 Builders、Fixtures 或 JSON 文件），避免在测试方法内硬编码大段数据；命名体现场景（如 `ValidEmployee`, `InvalidEmail`）。

---

## 3. 包与配置规划

### 3.1 当前已有（TestPackages.props）

- xUnit, xunit.runner.visualstudio
- Microsoft.NET.Test.Sdk
- Coverlet.collector
- FluentAssertions
- Moq

### 3.2 计划补充（按需加入 TestPackages.props 与对应项目）

| 用途               | 包                                                   | 项目             |
| ------------------ | ---------------------------------------------------- | ---------------- |
| 集成测试宿主       | Microsoft.AspNetCore.Mvc.Testing                     | IntegrationTests |
| 数据库集成测试     | Testcontainers.MsSqlServer（或 Testcontainers 系列） | IntegrationTests |
| 覆盖率报告（可选） | coverlet.reportgenerator                             | 构建/CI          |

---

## 4. 实施计划（建议顺序）

1. **UnitTests**
   - [ ] 为现有 Application Handlers 补全单元测试（Mock 依赖，断言业务与异常）。
   - [x] Employees: `GetEmployeeByIdQueryHandler`（查询单个员工）
   - [x] Employees: `CreateEmployeeCommandHandler`（创建员工）
   - [x] Employees: `UpdateEmployeeCommandHandler`（更新员工）
   - [x] Employees: `DeleteEmployeeCommandHandler`（删除员工）
   - [x] Employees: `GetEmployeesQueryHandler`（分页查询员工）
   - [x] Employees: `SearchEmployeesQueryHandler`（搜索员工）
   - [x] Employees: `GetEmployeesByDepartmentQueryHandler`（按部门查员工）
   - [x] Employees: `GetEmployeeHierarchyQueryHandler`（员工层级）
   - [x] Departments: `GetDepartmentByIdQueryHandler`、`CreateDepartmentCommandHandler`、`UpdateDepartmentCommandHandler`、`DeleteDepartmentCommandHandler`
   - [x] Departments: `GetDepartmentsQueryHandler`（分页）、`GetDepartmentsByParentQueryHandler`（按父级）、`GetDepartmentHierarchyQueryHandler`（层级）
   - [x] Positions: `GetPositionByIdQueryHandler`、`CreatePositionCommandHandler`、`UpdatePositionCommandHandler`、`DeletePositionCommandHandler`
   - [x] Positions: `GetPositionsQueryHandler`（分页）、`GetPositionsByDepartmentQueryHandler`（按部门）
   - [x] Permissions / Roles & Permissions: 所有 Role/Permission 相关 Handlers（`GetRolesQueryHandler`、`GetRoleByIdQueryHandler`、`GetRolesByEmployeeQueryHandler`、`GetEmployeeRolesQueryHandler`、`GetEmployeeRolesSearchQueryHandler`、`GetPermissionsQueryHandler`、`GetPermissionByIdQueryHandler`、`CreateRoleCommandHandler`、`UpdateRoleCommandHandler`、`DeleteRoleCommandHandler`、`AssignRoleToEmployeeCommandHandler`、`RemoveRoleFromEmployeeCommandHandler`、`CreatePermissionCommandHandler`、`UpdatePermissionCommandHandler`、`DeletePermissionCommandHandler`、`GetPermissionsByRoleQueryHandler` 等）。
     - [x] 已实现单元测试（核心场景）：`GetRolesQueryHandler`、`GetRoleByIdQueryHandler`、`GetRolesByEmployeeQueryHandler`、`GetEmployeeRolesQueryHandler`、`GetEmployeeRolesSearchQueryHandler`、`AssignRoleToEmployeeCommandHandler`、`RemoveRoleFromEmployeeCommandHandler`、`GetPermissionsQueryHandler`、`GetPermissionsByRoleQueryHandler`、`GetPermissionByIdQueryHandler`、`CreatePermissionCommandHandler`、`UpdatePermissionCommandHandler`、`DeletePermissionCommandHandler`、`UpdateRoleCommandHandler`、`DeleteRoleCommandHandler` 等（见 `Features/Permissions` 目录）。
   - [x] Notifications: 所有通知相关 Handlers（`CreateNotificationCommandHandler`、`DeleteNotificationCommandHandler`、`GetNotificationByIdQueryHandler`、`GetNotificationsQueryHandler`、`GetUnreadCountQueryHandler`、`MarkAllAsReadCommandHandler`、`ToggleReadStatusCommandHandler`、`MarkAsArchivedCommandHandler` 等）以及 `NotificationService` 的核心场景（创建通知、查询通知列表、已读状态、归档等）。
     - [x] 已实现单元测试：`CreateNotificationCommandHandler`、`DeleteNotificationCommandHandler`、`GetNotificationByIdQueryHandler`、`GetNotificationsQueryHandler`、`GetUnreadCountQueryHandler`、`MarkAllAsReadCommandHandler`、`ToggleReadStatusCommandHandler`、`MarkAsArchivedCommandHandler`（见 `Features/Notifications` 目录）。
   - [x] Contracts: `GetContractsQueryHandler`、`GetContractByIdQueryHandler`、`CreateContractCommandHandler`、`UpdateContractCommandHandler`、`DeleteContractCommandHandler`、`GetContractsByEmployeeQueryHandler`、`GetContractsByStatusQueryHandler`、`GetExpiredContractsQueryHandler`、`GetExpiringContractsQueryHandler` 等，以及 `ContractApprovalService` 的主要审批流程场景。
     - [x] 已实现单元测试：`GetContractsQueryHandler`、`GetContractByIdQueryHandler`、`GetContractsByEmployeeQueryHandler`、`GetContractsByStatusQueryHandler`、`CreateContractCommandHandler`、`UpdateContractCommandHandler`、`DeleteContractCommandHandler` 以及 `ContractApprovalService.SubmitForApprovalAsync` 的核心路径（见 `Features/Contracts` 与 `Services/Contracts` 目录）。
   - [x] Tasks: `GetTasksQueryHandler`、`GetTaskByIdQueryHandler`、`CreateTaskCommandHandler`、`UpdateTaskCommandHandler`、`DeleteTaskCommandHandler`，以及 `TaskService` 在任务分配、状态变更等核心场景。
     - [x] 已实现单元测试：`GetTasksQueryHandler`、`GetTaskByIdQueryHandler`、`CreateTaskCommandHandler`、`UpdateTaskCommandHandler`、`DeleteTaskCommandHandler`（见 `Features/Tasks` 目录）。
   - [x] Users: `CreateUserCommandHandler`、`UpdateUserCommandHandler`、`DeleteUserCommandHandler`、`GetUserWithEmployeeQueryHandler`、`GetUsersWithEmployeeQueryHandler`，以及 `UserService` 的关键逻辑（用户与员工关联、启用/禁用等）。
     - [x] 已实现单元测试：`CreateUserCommandHandler`、`UpdateUserCommandHandler`、`DeleteUserCommandHandler`、`GetUserWithEmployeeQueryHandler`、`GetUsersWithEmployeeQueryHandler`（见 `Features/Users` 目录）。
   - [ ] 为跨领域 Application Services 补充用例（例如 `AuditService`：审计日志 / 员工字段变更 / 权限变更 / 系统事件等场景；`CSVExportService`：不同实体导出；`EnumValueService`：枚举值查询聚合等）。
   - [ ] 为 Domain 关键逻辑补充用例（例如：Employee/Department/Position 层级关系、Contracts/Tasks 生命周期、Audit 相关实体的必填字段与默认值等）。
   - [ ] 配置并定期查看 Coverlet 覆盖率，向 70%/80% 目标靠拢。
2. **IntegrationTests**
   - [x] 引入 WebApplicationFactory，编写基础端到端用例（如健康检查、基础 CRUD API：Employees / Departments / Positions）。
     - [x] 已实现基础 WebApplicationFactory 集成测试：在 `GeneralWebApi.IntegrationTests` 项目中引入 `Microsoft.AspNetCore.Mvc.Testing` 并通过 `CustomWebApplicationFactory : WebApplicationFactory<Program>` 启动完整管道，编写 `TestControllerTests` 用例验证未知路由返回非 500（`Get_UnknownRoute_Should_Return_400`）以及基础业务路由 `/api/v1/Test/test` 正常返回非 500 状态（`Get_TestEndpoint_Should_Return_SomeStatus`）。
   - [x] 按需引入 Testcontainers，为依赖数据库的关键业务流程（如员工层级查询、部门层级、职位按部门查询）编写集成用例，并验证数据持久化正确性。
   - [x] （可选）为关键接口与安全敏感操作（如权限变更）添加简单性能/耗时断言与基础审计链路验证。
3. **CI / 规范**
   - [x] 在 CI 中执行单元测试、`EndpointAuthorizationTests`、`TestContainer/` 和端到端测试（`azure-pipelines.yml`）；`LocalTests/` 的其余测试需要本地数据库，只在本地运行。
   - [ ] 在 CI 中收集覆盖率（Coverlet 输出）。
   - [ ] （可选）配置 ReportGenerator，将覆盖率报告发布为制品或注释到 PR。

---

## 5. 参考命令

```bash
# 仅运行单元测试
dotnet test GeneralWebApi.UnitTests.csproj

# 仅运行集成测试
dotnet test GeneralWebApi.IntegrationTests.csproj

# 单元测试 + 代码覆盖率
dotnet test GeneralWebApi.UnitTests.csproj --collect:"XPlat Code Coverage"

# 运行全部测试
dotnet test
```

---

## 6. 文档与维护

- 本文件位于 `docs/backend/TEST_PLAN.md`，随测试类别或包变更一起更新。
- 新增测试类别（如“契约测试”“性能测试项目”）时，在本文档中补充项目名、职责与包依赖。
