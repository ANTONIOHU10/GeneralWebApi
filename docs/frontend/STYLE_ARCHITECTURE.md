# 🎨 GeneralWebApi 样式架构文档

## 📋 目录

- [架构概述](#架构概述)
- [文件结构](#文件结构)
- [设计系统](#设计系统)
- [主题系统](#主题系统)
- [组件样式](#组件样式)
- [工具类系统](#工具类系统)
- [使用指南](#使用指南)
- [最佳实践](#最佳实践)
- [迁移指南](#迁移指南)

---

## 🏗️ 架构概述

GeneralWebApi 采用**分层模块化样式架构**，基于 SCSS 和现代 CSS 特性构建。架构设计遵循以下原则：

- **🎯 模块化**：每个功能模块独立，职责清晰
- **🔄 可复用**：通过混入和工具类实现代码复用
- **🎨 主题化**：风格和明暗可以分别切换
- **📱 响应式**：内置响应式断点和适配
- **♿ 可访问**：遵循无障碍设计标准
- **⚡ 性能优化**：最小化CSS体积，优化加载速度

---

## 📁 文件结构

```
src/
├── styles.scss                  # 全局入口（Angular Material + main.scss）
└── styles/
    ├── main.scss                # 导入顺序：classic → 浅色 → 深色 → 其他风格
    ├── core/
    │   ├── _variable.scss       # $变量名，只是指向 CSS 变量，不含具体值
    │   ├── _mixin.scss          # 可复用混入
    │   └── _typography.scss     # 排版
    ├── themes/
    │   ├── _classic-style.scss  # 基础风格：具体的颜色、字体、间距、尺寸、圆角、阴影
    │   ├── _modern-style.scss   # 默认的现代风格：扁平、紧凑，只写和 classic 不同的值
    │   ├── _light-theme.scss    # 浅色：把色板分配给背景、文字、边框
    │   └── _dark-theme.scss     # 深色：同上
    └── components/              # 布局样式
```

---

## 🎨 设计系统

所有具体的值都在 `themes/_classic-style.scss`，组件里用 `core/_variable.scss` 的 `$` 名字，或直接用 `var(--...)`：

| 类型 | 组件里写 | 实际的 CSS 变量 |
|---|---|---|
| 随深浅变化的颜色（优先使用） | `var(--bg-surface)`、`var(--text-primary)`、`var(--color-primary-500)` | 在 `_light-theme` / `_dark-theme` 里定义 |
| 不随深浅变化的颜色 | `$primary-500`、`$white` | `--palette-primary-500`、`--palette-white` |
| 控件尺寸、侧边栏和顶部栏 | `$control-height-base`、`$sidebar-width` | `--control-height-base`、`--sidebar-width` |
| 光晕、淡色渐变、悬停上浮 | `decor($primary-500, 0.3)`、`lift(2px)` | 由 `--decoration` 控制：1 显示，0 关闭 |
| 间距、字号、圆角、阴影 | `$spacing-4`、`$font-size-sm`、`$border-radius-lg`、`$shadow-md` | `--spacing-4`、`--font-size-sm` … |

不要在组件里写具体的颜色、字号、间距或圆角，否则切换风格时这些地方不会变。

`$` 变量的值要到浏览器里才知道，所以编译时不能拿它计算：

```scss
// ❌ 无效的 CSS
box-shadow: 0 2px 8px rgba($primary-500, 0.3);
margin: -$spacing-2;

// ✅
box-shadow: 0 2px 8px with-alpha($primary-500, 0.3);
margin: calc(-1 * #{$spacing-2});
```

断点（`$breakpoint-*`）仍是固定值，因为媒体查询不能读取 CSS 变量。

---

## 🌓 主题系统

外观由两个互相独立的选择组成，都是 `<html>` 上的属性：

| 选择 | 属性 | 决定什么 |
|---|---|---|
| 风格 | `data-style="classic"` / `"modern"` | 色板、字体、间距、尺寸、圆角、阴影 |
| 深浅 | `data-theme="light"` / `"dark"` | 色板里的哪个颜色用作背景、文字、边框 |

```
组件 background: var(--bg-surface)
  → 深浅层  --bg-surface: var(--palette-gray-800)
  → 风格层  --palette-gray-800: #424242
```

切换只通过 `ThemeService`（`core/services/theme.service.ts`），它会保存选择，并在启动时恢复：

```typescript
private themeService = inject(ThemeService);

isDarkMode = this.themeService.isDarkMode; // signal
this.themeService.toggleDarkMode();
this.themeService.setStyle('modern');
```

- 切换时 `ThemeService` 给 `<html>` 加一帧 `theme-switching`，关闭所有 `transition`，让整个页面同时变色。
- 刷新时由 `index.html` 里的脚本在首次绘制前恢复选择。它和 `ThemeService` 的规则（存储的键、默认值）要一起修改。`angular.json` 里的 `inlineCritical` 要保持 `false`：内联的首屏样式只有浅色变量，深色用户会先看到浅色。

---

## 🧩 组件样式

### 页面布局组件

所有风格共用一套布局，风格只改变外观和尺寸：

- 侧边栏占满左侧高度，右侧依次是顶部栏（含面包屑）、页面内容和页脚。整个窗口滚动，侧边栏和顶部栏固定。
- 页面用 `app-base-private-page-container` 提供标题、总数（`count`）、返回链接（`backLabel`）、右侧按钮和标签页，不要自己写页面头部。
- `html` 的字号固定为 100%，所有风格的 `1rem` 都是 16px。风格只能用 `--font-size-*` 改文字大小，不要改 `html` 的字号，否则间距会一起缩放。
- 员工列表（`features/employees/employee-list`）是列表页的参考写法：按钮代替标签页、筛选栏、`•••` 行菜单、精简分页。样式来自 `_mixin.scss` 的 `@include list-page`，新的列表页直接引入它，不要复制样式。
- 审批详情（`features/contract-approvals/contract-approval-detail`）是详情页的参考写法：样式用 `detail-page` mixin；
  次要的危险操作（如“拒绝”）用按钮的 `outline-danger`，主操作用 `primary`。

#### 页面容器

```scss
.page-container {
  height: 100%;
  display: flex;
  flex-direction: column;
  background: var(--bg-primary);
}
```

#### 页面头部

```scss
.page-header {
  padding: $spacing-6;
  border-bottom: 1px solid var(--border-primary);
  background: var(--bg-surface);

  h2 {
    @include heading-style($font-size-2xl, $font-weight-semibold);
    margin: 0 0 $spacing-2 0;
    display: flex;
    align-items: center;
    gap: $spacing-2;

    .material-icons {
      font-size: $font-size-2xl;
      color: var(--color-primary-500);
    }
  }
}
```

### 表单组件

#### 表单区域

```scss
.form-section {
  margin-bottom: $spacing-6;

  h3 {
    color: var(--text-primary);
    border-bottom: 1px solid var(--border-primary);
    padding-bottom: $spacing-2;
    margin-bottom: $spacing-4;
  }
}

.form-row {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: $spacing-4;
  margin-bottom: $spacing-4;
}

.form-group {
  display: flex;
  flex-direction: column;

  label {
    color: var(--text-primary);
    font-weight: $font-weight-medium;
    margin-bottom: $spacing-1;
  }
}

.form-control {
  width: 100%;
  padding: $spacing-2 $spacing-3;
  border: 1px solid var(--border-primary);
  border-radius: var(--border-radius-base);
  background: var(--bg-surface);
  color: var(--text-primary);
  font-size: $font-size-sm;
  transition: border-color $duration-200 $ease-in-out;

  &:focus {
    outline: none;
    border-color: var(--color-primary-500);
    box-shadow: 0 0 0 3px with-alpha(var(--color-primary-500), 0.1);
  }
}
```

### 按钮组件

#### 基础按钮

```scss
.btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: $spacing-2 $spacing-4;
  border: 1px solid transparent;
  border-radius: var(--border-radius-base);
  font-size: $font-size-sm;
  font-weight: $font-weight-medium;
  text-decoration: none;
  cursor: pointer;
  transition: all $duration-200 $ease-in-out;

  &:focus {
    outline: 2px solid var(--color-primary-300);
    outline-offset: 2px;
  }

  &:disabled {
    opacity: 0.6;
    cursor: not-allowed;
  }
}

.btn-primary {
  background: var(--color-primary-500);
  color: var(--color-white);
  border-color: var(--color-primary-500);

  &:hover:not(:disabled) {
    background: var(--color-primary-600);
    border-color: var(--color-primary-600);
  }
}

.btn-secondary {
  background: transparent;
  color: var(--text-primary);
  border-color: var(--border-primary);

  &:hover:not(:disabled) {
    background: var(--bg-secondary);
  }
}
```

---

## ⚡ 工具类系统

### 布局工具类

```scss
// 显示
.d-none {
  display: none !important;
}
.d-block {
  display: block !important;
}
.d-flex {
  display: flex !important;
}
.d-grid {
  display: grid !important;
}

// Flexbox
.flex-row {
  flex-direction: row !important;
}
.flex-column {
  flex-direction: column !important;
}
.justify-center {
  justify-content: center !important;
}
.justify-between {
  justify-content: space-between !important;
}
.items-center {
  align-items: center !important;
}
.items-start {
  align-items: flex-start !important;
}
```

### 间距工具类

```scss
// 外边距
.m-0 {
  margin: 0 !important;
}
.m-2 {
  margin: $spacing-2 !important;
}
.m-4 {
  margin: $spacing-4 !important;
}
.mt-2 {
  margin-top: $spacing-2 !important;
}
.mb-4 {
  margin-bottom: $spacing-4 !important;
}

// 内边距
.p-0 {
  padding: 0 !important;
}
.p-2 {
  padding: $spacing-2 !important;
}
.p-4 {
  padding: $spacing-4 !important;
}
.pt-2 {
  padding-top: $spacing-2 !important;
}
.pb-4 {
  padding-bottom: $spacing-4 !important;
}
```

### 文字工具类

```scss
.text-center {
  text-align: center !important;
}
.text-left {
  text-align: left !important;
}
.text-right {
  text-align: right !important;
}
.font-bold {
  font-weight: $font-weight-bold !important;
}
.font-medium {
  font-weight: $font-weight-medium !important;
}
```

---

## 📖 使用指南

### 1. 在组件中使用

#### TypeScript 组件

```typescript
@Component({
  selector: 'app-example',
  templateUrl: './example.component.html',
  styleUrls: ['./example.component.scss'],
})
export class ExampleComponent {}
```

#### HTML 模板

```html
<div class="page-container">
  <div class="page-header">
    <h2>页面标题</h2>
  </div>
  <div class="page-content">
    <form class="employee-form">
      <div class="form-section">
        <div class="form-row">
          <div class="form-group">
            <label>标签</label>
            <input class="form-control" type="text" />
          </div>
        </div>
      </div>
    </form>
  </div>
</div>
```

#### SCSS 样式

```scss
@use '../../../../styles/core/variable' as *;
@use '../../../../styles/core/mixin' as *;

.example-component {
  // 使用全局样式类作为基础
  @extend .page-container;

  // 添加自定义样式
  .custom-element {
    color: var(--text-primary);
    margin: $spacing-4;

    // 使用混入
    @include flex-center;
  }

  // 响应式设计
  @include mobile-only {
    .form-row {
      grid-template-columns: 1fr;
    }
  }
}
```

### 2. 混入使用

#### 布局混入

```scss
.my-component {
  @include flex-center; // 居中布局
  @include flex-between; // 两端对齐
  @include card-base; // 卡片基础样式
  @include card-elevated; // 卡片阴影样式
}
```

#### 响应式混入

```scss
.responsive-component {
  // 桌面端样式
  padding: $spacing-6;

  // 平板端样式
  @include tablet-up {
    padding: $spacing-4;
  }

  // 移动端样式
  @include mobile-only {
    padding: $spacing-2;
  }
}
```

### 3. CSS 变量使用

```scss
.themed-component {
  // 使用主题变量
  background: var(--bg-surface);
  color: var(--text-primary);
  border: 1px solid var(--border-primary);

  // 使用颜色变量
  .accent {
    color: var(--color-primary-500);
  }
}
```

---

## 🎯 最佳实践

### 1. 命名规范

#### BEM 命名法

```scss
// 块（Block）
.card {
}

// 元素（Element）
.card__header {
}
.card__body {
}
.card__footer {
}

// 修饰符（Modifier）
.card--elevated {
}
.card--outlined {
}
.card__header--large {
}
```

#### 工具类命名

```scss
// 间距：{property}{sides}-{size}
.m-4 {
  margin: $spacing-4;
}
.mt-2 {
  margin-top: $spacing-2;
}
.px-3 {
  padding-left: $spacing-3;
  padding-right: $spacing-3;
}

// 颜色：{property}-{color}-{shade}
.text-primary {
  color: var(--text-primary);
}
.bg-surface {
  background: var(--bg-surface);
}
```

### 2. 组件开发流程

1. **分析需求**：确定组件功能和样式需求
2. **选择基础**：选择合适的全局样式类作为基础
3. **添加自定义**：在组件SCSS中添加特定样式
4. **响应式适配**：添加移动端适配
5. **测试主题**：确保明暗主题下正常显示

### 3. 性能优化

#### 避免重复样式

```scss
// ❌ 避免
.component-a {
  color: #333;
}
.component-b {
  color: #333;
}

// ✅ 推荐
.text-primary {
  color: var(--text-primary);
}
```

#### 使用混入复用

```scss
// ❌ 避免
.button-1 {
  padding: 8px 16px;
  border-radius: 4px;
}
.button-2 {
  padding: 8px 16px;
  border-radius: 4px;
}

// ✅ 推荐
@mixin button-base {
  padding: $spacing-2 $spacing-4;
  border-radius: var(--border-radius-base);
}

.button-1 {
  @include button-base;
}
.button-2 {
  @include button-base;
}
```

---

## 🔄 迁移指南

### 从内联样式迁移

#### 迁移前

```typescript
@Component({
  template: `
    <div style="color: #333; padding: 16px;">
      <button style="background: #2196f3; color: white;">
        按钮
      </button>
    </div>
  `,
  styles: [`
    .component {
      color: #333;
      background: #ffffff;
    }
  `]
})
```

#### 迁移后

```typescript
@Component({
  templateUrl: './component.html',
  styleUrls: ['./component.scss']
})
```

```html
<div class="page-container">
  <button class="btn btn-primary">按钮</button>
</div>
```

```scss
@use '../../../../styles/core/variable' as *;

.page-container {
  color: var(--text-primary);
  padding: $spacing-4;
}
```

### 从硬编码颜色迁移

#### 迁移前

```scss
.component {
  color: #333;
  background: #ffffff;
  border: 1px solid #e0e0e0;
}
```

#### 迁移后

```scss
.component {
  color: var(--text-primary);
  background: var(--bg-surface);
  border: 1px solid var(--border-primary);
}
```

---

## 🚀 扩展指南

### 添加新组件样式

1. 在 `components/` 目录创建新文件
2. 在 `main.scss` 中导入
3. 遵循现有命名规范
4. 添加响应式支持

### 添加新风格

1. 复制 `themes/_classic-style.scss`，把 `:root` 改成 `[data-style='<名称>']`，再修改值（没写的变量沿用 classic）
2. 在 `main.scss` 中，放在 `dark-theme` 之后导入
3. 在 `theme.service.ts` 的 `THEME_STYLES` 中加上名称（第一项是默认风格）

4. 在 `src/assets/i18n/*.json` 的 `settings.styles` 中加上显示名称，设置面板会自动列出

浅色和深色会自动生效。如果深色需要微调，写在 `[data-style='<名称>'][data-theme='dark']` 里。

### 添加新工具类

1. 在 `utilities/_utilities.scss` 中添加
2. 遵循现有命名规范
3. 使用设计令牌
4. 添加响应式变体

---

## 📚 参考资源

- [SCSS 官方文档](https://sass-lang.com/documentation)
- [CSS 自定义属性](https://developer.mozilla.org/en-US/docs/Web/CSS/--*)
- [BEM 命名规范](http://getbem.com/)
- [设计令牌规范](https://spectrum.adobe.com/page/design-tokens/)

---

## 🤝 贡献指南

1. 遵循现有代码风格
2. 添加必要的注释
3. 确保响应式兼容
4. 测试主题切换
5. 更新相关文档

---

_最后更新：2026年12月_

