/**
 * useComposeStore 单元测试
 *
 * 测试 Docker Compose 页面状态管理 Store 的所有状态和操作。
 * 覆盖：
 * - 初始状态验证
 * - 项目选择与切换
 * - 编辑器内容管理
 * - Tab 切换
 * - 日志面板控制
 * - 搜索关键词
 * - 模板分类筛选
 * - 状态重置
 *
 * Requirements: 10.1
 */

import { act } from "@testing-library/react";
import {
  useComposeStore,
  selectSelectedProjectId,
  selectEditorContent,
  selectHasUnsavedChanges,
  selectActiveTab,
  selectLogPanelState,
  selectSearchKeyword,
  selectTemplateCategoryFilter,
} from "@/stores/useComposeStore";
import type { ComposeTab } from "@/stores/useComposeStore";

describe("useComposeStore", () => {
  // 每个测试前重置 store 到初始状态
  beforeEach(() => {
    act(() => {
      useComposeStore.getState().reset();
    });
  });

  // ============================================
  // 初始状态测试
  // ============================================

  describe("初始状态", () => {
    it("所有状态应为默认值", () => {
      const state = useComposeStore.getState();

      expect(state.selectedProjectId).toBeNull();
      expect(state.editorContent).toBe("");
      expect(state.hasUnsavedChanges).toBe(false);
      expect(state.activeTab).toBe("editor");
      expect(state.isLogPanelExpanded).toBe(false);
      expect(state.isLogAutoScroll).toBe(true);
      expect(state.searchKeyword).toBe("");
      expect(state.templateCategoryFilter).toBeNull();
    });
  });

  // ============================================
  // 项目选择测试
  // ============================================

  describe("selectProject", () => {
    it("应能选中一个项目并设置编辑器内容", () => {
      const projectId = "project-123";
      const content = 'version: "3"\nservices:\n  web:\n    image: nginx';

      act(() => {
        useComposeStore.getState().selectProject(projectId, content);
      });

      const state = useComposeStore.getState();
      expect(state.selectedProjectId).toBe(projectId);
      expect(state.editorContent).toBe(content);
      expect(state.hasUnsavedChanges).toBe(false);
      expect(state.activeTab).toBe("editor");
    });

    it("选中项目时不传内容应将编辑器内容设为空字符串", () => {
      act(() => {
        useComposeStore.getState().selectProject("project-456");
      });

      expect(useComposeStore.getState().editorContent).toBe("");
    });

    it("切换项目应重置未保存标记和活动 Tab", () => {
      // 先选中一个项目并修改内容
      act(() => {
        useComposeStore.getState().selectProject("project-1", "content-1");
        useComposeStore.getState().setEditorContent("modified-content");
        useComposeStore.getState().setActiveTab("services");
      });

      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);
      expect(useComposeStore.getState().activeTab).toBe("services");

      // 切换到另一个项目
      act(() => {
        useComposeStore.getState().selectProject("project-2", "content-2");
      });

      const state = useComposeStore.getState();
      expect(state.selectedProjectId).toBe("project-2");
      expect(state.editorContent).toBe("content-2");
      expect(state.hasUnsavedChanges).toBe(false);
      expect(state.activeTab).toBe("editor");
    });

    it("传 null 应取消选中项目", () => {
      act(() => {
        useComposeStore.getState().selectProject("project-1", "content");
      });

      act(() => {
        useComposeStore.getState().selectProject(null);
      });

      const state = useComposeStore.getState();
      expect(state.selectedProjectId).toBeNull();
      expect(state.editorContent).toBe("");
      expect(state.hasUnsavedChanges).toBe(false);
    });
  });

  // ============================================
  // 编辑器内容管理测试
  // ============================================

  describe("setEditorContent", () => {
    it("应更新编辑器内容并标记为有未保存修改", () => {
      const newContent = 'version: "3.8"\nservices:\n  db:\n    image: mysql:8';

      act(() => {
        useComposeStore.getState().setEditorContent(newContent);
      });

      const state = useComposeStore.getState();
      expect(state.editorContent).toBe(newContent);
      expect(state.hasUnsavedChanges).toBe(true);
    });

    it("设置空字符串也应标记为有未保存修改", () => {
      // 先设置一些内容
      act(() => {
        useComposeStore.getState().selectProject("p1", "initial-content");
      });

      // 清空内容
      act(() => {
        useComposeStore.getState().setEditorContent("");
      });

      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);
      expect(useComposeStore.getState().editorContent).toBe("");
    });

    it("多次修改内容应始终保持未保存标记", () => {
      act(() => {
        useComposeStore.getState().setEditorContent("content-1");
      });
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);

      act(() => {
        useComposeStore.getState().setEditorContent("content-2");
      });
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);
      expect(useComposeStore.getState().editorContent).toBe("content-2");
    });
  });

  describe("markAsSaved", () => {
    it("应将未保存标记重置为 false", () => {
      act(() => {
        useComposeStore.getState().setEditorContent("some-content");
      });
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);

      act(() => {
        useComposeStore.getState().markAsSaved();
      });
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(false);
    });

    it("在没有未保存修改时调用也不应出错", () => {
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(false);

      act(() => {
        useComposeStore.getState().markAsSaved();
      });
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(false);
    });
  });

  // ============================================
  // Tab 切换测试
  // ============================================

  describe("setActiveTab", () => {
    const allTabs: ComposeTab[] = [
      "editor",
      "services",
      "environment",
      "versions",
    ];

    it.each(allTabs)('应能切换到 "%s" Tab', (tab) => {
      act(() => {
        useComposeStore.getState().setActiveTab(tab);
      });

      expect(useComposeStore.getState().activeTab).toBe(tab);
    });

    it("连续切换 Tab 应正确更新", () => {
      act(() => {
        useComposeStore.getState().setActiveTab("services");
      });
      expect(useComposeStore.getState().activeTab).toBe("services");

      act(() => {
        useComposeStore.getState().setActiveTab("environment");
      });
      expect(useComposeStore.getState().activeTab).toBe("environment");

      act(() => {
        useComposeStore.getState().setActiveTab("editor");
      });
      expect(useComposeStore.getState().activeTab).toBe("editor");
    });
  });

  // ============================================
  // 日志面板控制测试
  // ============================================

  describe("日志面板", () => {
    describe("toggleLogPanel", () => {
      it("应切换日志面板展开状态", () => {
        expect(useComposeStore.getState().isLogPanelExpanded).toBe(false);

        act(() => {
          useComposeStore.getState().toggleLogPanel();
        });
        expect(useComposeStore.getState().isLogPanelExpanded).toBe(true);

        act(() => {
          useComposeStore.getState().toggleLogPanel();
        });
        expect(useComposeStore.getState().isLogPanelExpanded).toBe(false);
      });
    });

    describe("setLogPanelExpanded", () => {
      it("应直接设置日志面板展开状态", () => {
        act(() => {
          useComposeStore.getState().setLogPanelExpanded(true);
        });
        expect(useComposeStore.getState().isLogPanelExpanded).toBe(true);

        act(() => {
          useComposeStore.getState().setLogPanelExpanded(false);
        });
        expect(useComposeStore.getState().isLogPanelExpanded).toBe(false);
      });

      it("设置相同值不应出错", () => {
        act(() => {
          useComposeStore.getState().setLogPanelExpanded(false);
        });
        expect(useComposeStore.getState().isLogPanelExpanded).toBe(false);
      });
    });

    describe("toggleLogAutoScroll", () => {
      it("应切换日志自动滚动状态", () => {
        // 初始为 true
        expect(useComposeStore.getState().isLogAutoScroll).toBe(true);

        act(() => {
          useComposeStore.getState().toggleLogAutoScroll();
        });
        expect(useComposeStore.getState().isLogAutoScroll).toBe(false);

        act(() => {
          useComposeStore.getState().toggleLogAutoScroll();
        });
        expect(useComposeStore.getState().isLogAutoScroll).toBe(true);
      });
    });

    describe("setLogAutoScroll", () => {
      it("应直接设置日志自动滚动状态", () => {
        act(() => {
          useComposeStore.getState().setLogAutoScroll(false);
        });
        expect(useComposeStore.getState().isLogAutoScroll).toBe(false);

        act(() => {
          useComposeStore.getState().setLogAutoScroll(true);
        });
        expect(useComposeStore.getState().isLogAutoScroll).toBe(true);
      });
    });
  });

  // ============================================
  // 搜索关键词测试
  // ============================================

  describe("setSearchKeyword", () => {
    it("应设置搜索关键词", () => {
      act(() => {
        useComposeStore.getState().setSearchKeyword("nginx");
      });

      expect(useComposeStore.getState().searchKeyword).toBe("nginx");
    });

    it("应能清空搜索关键词", () => {
      act(() => {
        useComposeStore.getState().setSearchKeyword("mysql");
      });

      act(() => {
        useComposeStore.getState().setSearchKeyword("");
      });

      expect(useComposeStore.getState().searchKeyword).toBe("");
    });

    it("应支持中文搜索关键词", () => {
      act(() => {
        useComposeStore.getState().setSearchKeyword("数据库");
      });

      expect(useComposeStore.getState().searchKeyword).toBe("数据库");
    });

    it("应支持包含空格的搜索关键词", () => {
      act(() => {
        useComposeStore.getState().setSearchKeyword("my project");
      });

      expect(useComposeStore.getState().searchKeyword).toBe("my project");
    });
  });

  // ============================================
  // 模板分类筛选测试
  // ============================================

  describe("setTemplateCategoryFilter", () => {
    it("应设置模板分类筛选", () => {
      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter("数据库");
      });

      expect(useComposeStore.getState().templateCategoryFilter).toBe("数据库");
    });

    it("应能切换到不同分类", () => {
      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter("数据库");
      });

      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter("Web 服务器");
      });

      expect(useComposeStore.getState().templateCategoryFilter).toBe(
        "Web 服务器"
      );
    });

    it("传 null 应清除分类筛选（显示所有分类）", () => {
      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter("开发工具");
      });

      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter(null);
      });

      expect(useComposeStore.getState().templateCategoryFilter).toBeNull();
    });
  });

  // ============================================
  // 状态重置测试
  // ============================================

  describe("reset", () => {
    it("应将所有状态重置为初始值", () => {
      // 修改所有状态
      act(() => {
        const store = useComposeStore.getState();
        store.selectProject("project-1", "yaml-content");
        store.setEditorContent("modified-content");
        store.setActiveTab("versions");
        store.setLogPanelExpanded(true);
        store.setLogAutoScroll(false);
        store.setSearchKeyword("test");
        store.setTemplateCategoryFilter("数据库");
      });

      // 验证状态已修改
      const modifiedState = useComposeStore.getState();
      expect(modifiedState.selectedProjectId).toBe("project-1");
      expect(modifiedState.hasUnsavedChanges).toBe(true);
      expect(modifiedState.activeTab).toBe("versions");
      expect(modifiedState.isLogPanelExpanded).toBe(true);
      expect(modifiedState.isLogAutoScroll).toBe(false);
      expect(modifiedState.searchKeyword).toBe("test");
      expect(modifiedState.templateCategoryFilter).toBe("数据库");

      // 重置
      act(() => {
        useComposeStore.getState().reset();
      });

      // 验证所有状态回到初始值
      const resetState = useComposeStore.getState();
      expect(resetState.selectedProjectId).toBeNull();
      expect(resetState.editorContent).toBe("");
      expect(resetState.hasUnsavedChanges).toBe(false);
      expect(resetState.activeTab).toBe("editor");
      expect(resetState.isLogPanelExpanded).toBe(false);
      expect(resetState.isLogAutoScroll).toBe(true);
      expect(resetState.searchKeyword).toBe("");
      expect(resetState.templateCategoryFilter).toBeNull();
    });
  });

  // ============================================
  // 选择器测试
  // ============================================

  describe("选择器", () => {
    it("selectSelectedProjectId 应返回当前选中的项目 ID", () => {
      act(() => {
        useComposeStore.getState().selectProject("proj-abc");
      });

      expect(selectSelectedProjectId(useComposeStore.getState())).toBe(
        "proj-abc"
      );
    });

    it("selectEditorContent 应返回编辑器内容", () => {
      act(() => {
        useComposeStore.getState().setEditorContent("yaml-content");
      });

      expect(selectEditorContent(useComposeStore.getState())).toBe(
        "yaml-content"
      );
    });

    it("selectHasUnsavedChanges 应返回未保存修改标记", () => {
      expect(selectHasUnsavedChanges(useComposeStore.getState())).toBe(false);

      act(() => {
        useComposeStore.getState().setEditorContent("new-content");
      });

      expect(selectHasUnsavedChanges(useComposeStore.getState())).toBe(true);
    });

    it("selectActiveTab 应返回当前活动 Tab", () => {
      act(() => {
        useComposeStore.getState().setActiveTab("environment");
      });

      expect(selectActiveTab(useComposeStore.getState())).toBe("environment");
    });

    it("selectLogPanelState 应返回日志面板状态对象", () => {
      act(() => {
        useComposeStore.getState().setLogPanelExpanded(true);
        useComposeStore.getState().setLogAutoScroll(false);
      });

      const logState = selectLogPanelState(useComposeStore.getState());
      expect(logState.isExpanded).toBe(true);
      expect(logState.isAutoScroll).toBe(false);
    });

    it("selectSearchKeyword 应返回搜索关键词", () => {
      act(() => {
        useComposeStore.getState().setSearchKeyword("redis");
      });

      expect(selectSearchKeyword(useComposeStore.getState())).toBe("redis");
    });

    it("selectTemplateCategoryFilter 应返回模板分类筛选", () => {
      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter("应用平台");
      });

      expect(selectTemplateCategoryFilter(useComposeStore.getState())).toBe(
        "应用平台"
      );
    });
  });

  // ============================================
  // 复合操作场景测试
  // ============================================

  describe("复合操作场景", () => {
    it("完整的项目编辑工作流", () => {
      // 1. 选中项目
      act(() => {
        useComposeStore
          .getState()
          .selectProject("proj-1", "initial-yaml-content");
      });

      expect(useComposeStore.getState().selectedProjectId).toBe("proj-1");
      expect(useComposeStore.getState().editorContent).toBe(
        "initial-yaml-content"
      );
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(false);

      // 2. 编辑内容
      act(() => {
        useComposeStore.getState().setEditorContent("modified-yaml-content");
      });

      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);

      // 3. 切换到服务 Tab 查看
      act(() => {
        useComposeStore.getState().setActiveTab("services");
      });

      expect(useComposeStore.getState().activeTab).toBe("services");
      // 切换 Tab 不应影响未保存标记
      expect(useComposeStore.getState().hasUnsavedChanges).toBe(true);

      // 4. 保存
      act(() => {
        useComposeStore.getState().markAsSaved();
      });

      expect(useComposeStore.getState().hasUnsavedChanges).toBe(false);
      expect(useComposeStore.getState().editorContent).toBe(
        "modified-yaml-content"
      );
    });

    it("搜索和筛选组合操作", () => {
      // 设置搜索关键词
      act(() => {
        useComposeStore.getState().setSearchKeyword("web");
      });

      // 设置模板分类筛选
      act(() => {
        useComposeStore.getState().setTemplateCategoryFilter("Web 服务器");
      });

      const state = useComposeStore.getState();
      expect(state.searchKeyword).toBe("web");
      expect(state.templateCategoryFilter).toBe("Web 服务器");

      // 清除搜索但保留筛选
      act(() => {
        useComposeStore.getState().setSearchKeyword("");
      });

      expect(useComposeStore.getState().searchKeyword).toBe("");
      expect(useComposeStore.getState().templateCategoryFilter).toBe(
        "Web 服务器"
      );
    });

    it("日志面板操作不影响其他状态", () => {
      // 设置一些状态
      act(() => {
        useComposeStore
          .getState()
          .selectProject("proj-1", "content");
        useComposeStore.getState().setActiveTab("services");
      });

      // 操作日志面板
      act(() => {
        useComposeStore.getState().toggleLogPanel();
        useComposeStore.getState().toggleLogAutoScroll();
      });

      // 验证日志面板状态已改变
      expect(useComposeStore.getState().isLogPanelExpanded).toBe(true);
      expect(useComposeStore.getState().isLogAutoScroll).toBe(false);

      // 验证其他状态未受影响
      expect(useComposeStore.getState().selectedProjectId).toBe("proj-1");
      expect(useComposeStore.getState().editorContent).toBe("content");
      expect(useComposeStore.getState().activeTab).toBe("services");
    });
  });
});
