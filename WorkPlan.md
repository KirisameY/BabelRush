# Roadmap

*A Legend Began Here*

## 首要目标

- [x] 一个可运行的纵向切片 - 卡牌到打出
- [x] 卡牌/实体等对象的完整显示框架
- [ ] 实际进行游戏的另一个需求：进入/离开战斗判定及战斗信息/阵营系统
    - [x] 战斗管理器及相关API
    - [x] 通过技术性实体实现遇敌功能
- [x] 随机器系统
- [x] 卡牌区逻辑
- [x] GamePlay 事件总线处理器的自动注册
- [x] 资源加载
- [ ] 核心游戏循环所需的更多系统
  - [x] 实体类型及其注册表
  - [x] 实体行为抽象接口、注册表及 Record 实体类型接入
  - [x] 格挡/护盾系统 & 伤害系统
  - [ ] 關卡 & 房间及其注册表
    - [x] 骨架  
    - [x] 实体进出房间判定与关卡进度推进
    - [ ] 關卡生成器
  - [ ] 关卡路线图 & 路线选择
  - [ ] 卡牌分类 & 稀有度
    - [x] 卡牌标签（Tags）与卡池（explicit / filter / merged）
  - [ ] 遗物 & 奖励表
    - [x] 掉落表与战斗结算骨架
  - [x] 开局信息（GameStartInfo / game_start 注册表）
  - [x] 帧末延迟队列、场景/房间骨架解嵌套与伤害致死时序修正
  - [x] 自定义 SceneTree 启动引导（BabelRushSceneTree）与加载进度界面
  - [x] 主界面、开局角色选择界面与进退局闭环（Main.tscn / MainMenuUI / CharacterSelectUI）
- [ ] 其它基础游戏 UI
  - [ ] 牌堆/牌组视图界面
  - [ ] AP 视图
  - [ ] 卡牌详细信息显示
  - [ ] 实体 sprite / 名称
  - [ ] 含护盾/格挡及数显的血条 UI
- [ ] 特殊UI/特效显示
  - [ ] 先设计一个向UI层传递信息并且UI层能多态适配的框架
  - [ ] 目标选择高亮
- [ ] 时间倍率系统 / 子弹时间
  - [ ] Core 实现
  - [ ] 预留限制玩家能力（子弹时间倍率、时间限制、AP回复惩罚等）的接入框架
  - [ ] UI 接入
- [ ]

## 近期需要的关键目标

- [x] lib 重构：事件总线的事件基类交由使用侧决定
    - 目的：将游戏事件和生命周期事件等分为不同基类，利用类型检查根本上杜绝业务层意外串线的问题。
    - 最晚交付时间：toml 资源加载系统施工前
- [x] lib 重构：为NotifiableList提供一套能对接库里批量通知的方法
- [x] lib 重构：NotifiableCollection
- [x] core：LimitModifier 及其应用
- [x] core 重构：Type 对象基础接口仅保留 id 属性和创建实例的功能，具体依赖转至具体实现
- [x] core 新增：日志框架
- [x] core 重构：「多态反序列化」以及「Converter」、「TypeInfo解析规则」改为从程序集中动态反射收集注册项然后再用于创建context
- [x] core 重构：「GamePlayEventHandler」改为创建实例+可选Disposable、更名为"AttachedGamePlayLogic"
- [x] core：统一常规注册器的便捷创建

## 琐碎的短期目标

- [x] Empty_Property_Name_Notifies_Every_Mapped_Property 这种实际上针对的不是具体类型而是基类行为的东西都改成对基类的测试
- [ ]

## 顺带做了的事情

- [x] 处理了一下理论存在循环依赖的部分的实现方式，不再通过预先构造参数实现
- [x] 提取了 VM 上包装集合的实现，大幅精简了 VM 代码
- [x] 测试框架统一到 xunit.v3（Mvvm.Test 2.9.3 → 4.0.2，两个测试项目都直接跑 exe）
- [x] 给 GamePlay 上附加的实际上无需多态的类型拆成使用 ConditionalWeakTable 存储的 extension 属性
- [x] 

## 日后再说的重要目标

- [x] 重构手牌
- [ ] 在demo之後的階段徹底整理一下隨機域和隨機域的使用規則
- [ ] Card 上的 Actions 改成可操作列表并带上通知
- [ ] 为游戏文本提供 format 参数和配套逻辑
- [ ] 卡牌选中时高亮自动选择的目标
- [ ] 已加载的语言选项列表/选择切换/刷新
- [ ] 攻击、打牌等操作加入表示结果的返回值
- [ ] 卡牌需要一個自身能否打出的檢定
- [ ] Entity這樣的零散對象可能需要創建時綁定一個GamePlay，如果有沒有附加到GamePlay的對象發出事件的需要的話

## 不急的琐碎目标

- [ ] Notifiable 批量相关操作出现异常时携带一个上下文把比如传入的值带上，方便外层创建了Disposable之类的场合进行同步回滚

## bugs

- [x] CardCost field 初始为 0 故输入 0 时不更新而 UI 占位符显示为 12
- [x] 手牌数量较少时 hover 状态下牌的UI位置会更靠下
- [x] HashCode.Combine 只在同一個進程期間具備穩定性，亟需修復
- [ ]
