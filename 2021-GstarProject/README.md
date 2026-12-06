# 2021 GSTAR Project - 용사(?)의 모험

## 프로젝트 정보
- 기간 : 2021/09/27 ~ 2021/11/16
- 장르 : RPG(3D, Polygon)
- 플랫폼 : PC
- 개발환경 : Unity, C#
- 인원 : 3인 (프로그래머 2, 그래픽/사운드 1)

## 프로젝트 인원 및 역할
- hyeon0316(김현진) : 기획, 프로그래머
- kiom485 : 프로그래머
- Maruber : 그래픽, 사운드, UI 일부

## 담당 범위
**적 AI와 인벤토리**

| 영역 | 내용 |
|---|---|
| 적 | 생명체 공통 부모 `LivingEntity`, 근접 `Enemy`, 원거리 `Enemy_Far`, 보스 `Boss`와 스킬 판정 3종, 스폰, 데미지 텍스트·HP바 |
| 인벤토리 | 인벤토리·장비창·퀵슬롯, 드래그 앤 드롭, 수량 입력, 툴팁, 스킬 쿨타임 UI |
| 기타 | 로딩 씬, 타이틀 |

플레이어는 팀원과 공동 작업, NPC·퀘스트·대화와 플레이어 스킬은 팀원 담당.

## <a id="toc"></a>목차

- [적 AI](#enemy-ai)
- [보스 패턴](#boss-pattern)
- [인벤토리](#inventory)

## 코드

### <a id="enemy-ai"></a>적 AI

`LivingEntity`가 체력·피격·사망을 담고, 플레이어와 적 3종(`Enemy`, `Enemy_Far`, `Boss`)이 이를 상속함.
공격하는 쪽은 상대가 누구든 `LivingEntity.OnDamage()`만 호출함.
공통 부모의 형태는 유니티 입문서 예제 구조를 바탕으로 함.

**1. 원거리 적의 정지 거리를 개체마다 다르게**

원거리 적이 모두 같은 거리에서 멈추면 플레이어 주위에 한 줄로 늘어섬.
생성 시 `stoppingDistance`를 7~10 사이에서 무작위로 정해, 여러 마리가 서로 다른 거리에 흩어져 공격함.
```csharp
    //추적 대상과의 멈춤 거리 랜덤하게 설정하기(7~10사이), 적이 뭉쳐있는 것보다 산개된 모습을 주기 위해서
    pathFinder.stoppingDistance = Random.Range(7, 11);
}
```
[`Enemy_Far.cs` L97-100 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Enemy/Enemy_Far.cs#L97-L100)

**2. 아이템별 확률 드랍**

적마다 드랍 아이템 목록과 확률 배열을 인스펙터에서 지정하고, 사망 시 아이템마다 따로 확률을 굴림.
<details><summary>코드 펼치기 (31줄)</summary>

```csharp
public override void Die()
{
    Player.inst.ExpPlus(enemyExp);
    enemyHpBarSlider.gameObject.SetActive(false);
    nameObject.gameObject.SetActive(false);
    //다른 AI를 방해하지 않도록 자신의 모든 콜라이더를 비활성화
    Collider[] enemyColliders = GetComponents<Collider>();
    for (int i = 0; i < enemyColliders.Length; i++)
    {
        enemyColliders[i].enabled = false;
    }
    //AI추적을 중지하고 네비메쉬 컴포넌트를 비활성화
    SetNaviStop(true);
    pathFinder.enabled = false;
    canMove = false;
    canAttack = false;
    //사망 애니메이션 재생
    enemyAnimator.ResetTrigger("Hit");
    enemyAnimator.SetTrigger("doDie");
    GameObject[] newItem;
    newItem = new GameObject[_item.Length];
    //LivingEntity의 Die()를 실행하여 기본 사망 처리 실행
    for (int i = 0; i < _item.Length; i++)
    {
        float k = Random.Range(0, 100);
        if (_dropP[i] > k)
            newItem[i] = Instantiate(_item[i], transform.position + transform.up , Quaternion.identity);
    }
    base.Die();
    Invoke("DestroyEnemy", 2f);
}
```

</details>
[`Enemy.cs` L266-305 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Enemy/Enemy.cs#L266-L305)

<sub>[↑ 목차](#toc)</sub>

### <a id="boss-pattern"></a>보스 패턴

**1. 거리와 페이즈에 따른 행동 선택**

사거리 안이면 기본 공격, 사거리 밖이면 추적하면서 일정 확률로 스킬을 씀.
2페이즈 스킬과 장판은 체력이 기준 이하로 내려간 뒤에만 후보에 들어감.
```csharp
public virtual void Attack()//추적 대상과의 거리에 따라 공격 실행
{
    //자신이 사망X, 추적 대상과의 거리이 공격 사거리 안에 있다면(기본공격)
    if (!dead && dist < attackRange)
    {
        // ...
    }
    else//공격 반경 밖에 있을 경우 추적하기
    {
        // ...
    }
}
```
[`Boss.cs` L197-243 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Enemy/Boss.cs#L197-L243)

**2. 2페이즈 진입 시 그로기 후 장판 예고**

2페이즈에 들어가면 보스가 5초간 기절해 플레이어에게 공격 기회를 주고, 기절이 끝나면 플레이어 머리 위에 표식을 띄워 장판 패턴을 예고함.
장판은 발동 전까지 플레이어를 따라오다가, 발동하는 순간 그 자리에 멈춰 터짐.
<details><summary>코드 펼치기 (29줄)</summary>

```csharp
IEnumerator TrapOn()
{
    TrapOnTime = true;
    for(int i =0; i<8;i++)
    {
        skill_Trap.SetActive(false);
        yield return new WaitForSeconds(1.2f);
        skill_Trap.SetActive(true);
        SoundManager.inst.SFXPlay("EKrEKr", SoundManager.inst.bossList[2]);
        yield return new WaitForSeconds(1.2f);
        skill_Trap.SetActive(false);
    }
    TrapOnTime = false;
}
IEnumerator StunOn()
{
    StunEffect.SetActive(true);
    AllStop = true;
    StopPathFinder(true);
    canMove = false;
    canAttack = false;
    canStun = true;
    yield return new WaitForSeconds(5f);
    StunEffect.SetActive(false);
    canStun = false;
    _StunOn = false;
    AllStop = false;
    Player.inst.TrapTarget.SetActive(true);//기절시간이 끝난 뒤 플레이어에게 해골표시
}
```

</details>
[`Boss.cs` L245-274 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Enemy/Boss.cs#L245-L274)

**3. 스킬 판정을 공통 부모로 묶음**

스킬 판정 3종이 `BossAttackState`를 상속해 충돌 시 대미지 처리를 공유함.
한 번 맞히면 판정 오브젝트를 바로 제거해, 이펙트가 남아 있는 동안 여러 번 맞는 문제를 막음.
```csharp
public void TagCheck(Collider other, float dmg)
{
    SetDmg(dmg);
    if (other.tag == "Player")
    {
        if(skillSound!=null)
            SoundManager.inst.SFXPlay(skillSound.name, skillSound);
        Debug.Log("[Player] , 데미지 :" + dmg);
        OnDamageEvent(other.gameObject);
        Destroy(this.gameObject); //이펙트가 사라져도 계속 데미지 받는 것 방지
    }
}
```
[`BossAttackState.cs` L9-20 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Enemy/BossAttackState.cs#L9-L20)

기본 공격과 스킬 생성은 애니메이션 이벤트로 호출해, 휘두르는 프레임에 맞춰 대미지가 들어감.

- 개선점

| 항목 | 문제 | 개선 방향 |
|---|---|---|
| 불리언 플래그 다발 | `AllStop`, `_IsInFirstSkill`, `_StunOn`, `NextPageOn` 조합으로 상태를 표현해, 패턴이 늘수록 검증이 어려움 | 상태 `enum` 하나로 압축 |
| 밸런스 수치가 매직 넘버 | 확률 `Random.Range(0, 30)`, 페이즈 체력 `15000`, 대기 시간 `1.25f` 등이 코드에 고정 | 패턴 조건·가중치를 데이터로 분리 |
| 스킬 대기 시간 하드코딩 | 애니메이션 길이와 손으로 맞춰져 있어 모션 교체 시 어긋남 | 애니메이션 이벤트로 종료를 통지받음 |
| 코루틴 중복 실행 가드 없음 | 확률이 연속으로 맞으면 같은 스킬 코루틴이 겹쳐 실행될 수 있음 | 실행 중인 코루틴 핸들 보관 후 중복 차단 |

<sub>[↑ 목차](#toc)</sub>

### <a id="inventory"></a>인벤토리

`Slot` 하나가 Unity `EventSystem` 인터페이스 7종을 구현해 클릭·드래그·드롭·툴팁을 모두 처리함.
```csharp
public class Slot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
```
[`Slot.cs` L6 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Inventory/Slot.cs#L6)

**1. 드래그 중개자를 출처별로 분리**

`DragSlot`(인벤토리), `DragSlot_Equip`(장비창), `DragSlot_Used`(퀵슬롯) 3종을 두고, 드롭받는 쪽이 어느 중개자에 값이 들어있는지로 분기함.
드롭받는 슬롯이 "어디서 왔는지"만 판단하면 되므로, 슬롯 종류가 늘어도 받는 쪽에 케이스 하나만 추가하면 됨.
```csharp
public void OnDrop(PointerEventData eventData) //다른 슬롯 위에서 드래그가 끝날때 호출
{
    if (DragSlot.instance.dragSlot != null)//빈슬롯을 드래그해서 Null 참조를 발생하는 것을 방지
        ChangeSlot();


    if (DragSlot_Equip.instance.dragSlot_Equip != null)
    {
        Inter_ChangeSlot();
    }

    if (DragSlot_Used.instance.dragSlot_Used != null)
    {
        Inter_Change_uSlot();
    }
}
```
[`Slot.cs` L232-247 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Inventory/Slot.cs#L232-L247)

**2. 백업 후 되쓰기로 교환 처리**

목적지 아이템을 먼저 복사해두고 덮어쓴 뒤, 백업본을 원본 슬롯에 되쓰는 순서.
자기 자신에게 드롭해도 데이터가 유실되지 않고, 빈 슬롯 이동 / 동일 소모품 합치기 / 스왑 세 경우를 한 흐름에서 처리함.
```csharp
private void ChangeSlot()//a와 b의 자리를 바꿀 때,
{
    Item _tempItem = item; //드래그가 끝날때 복사될 b(드래그가 끝나는 시점에서 해당 슬롯에 있었던 아이템정보를 복사함)
    int _tempItemCount = itemCount;
    if (_tempItem == null)
        AddItem(DragSlot.instance.dragSlot.item, DragSlot.instance.dragSlot.itemCount);//b 자리에 a가 들감
    else if (DragSlot.instance.dragSlot.item.itemName == item.itemName)//인벤창에서 같은 아이템을 드래그로 합칠 때
    {
        if (DragSlot.instance.dragSlot.item.itemType == Item.ItemType.Used)
            SetSlotCount(DragSlot.instance.dragSlot.itemCount);
    }
    if (_tempItem != null && DragSlot.instance.dragSlot.item.itemName != item.itemName)//a자리에 b가 들어갈 때
    {
        AddItem(DragSlot.instance.dragSlot.item, DragSlot.instance.dragSlot.itemCount);
        DragSlot.instance.dragSlot.AddItem(_tempItem, _tempItemCount);//a와 b가 교환할 때
    }
    else
        DragSlot.instance.dragSlot.ClearSlot();//빈자리로 이동할 때
}
```
[`Slot.cs` L309-330 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Inventory/Slot.cs#L309-L330)

**3. 아이템 타입에 따라 획득 방식을 나눔**

장비는 개별 인스턴스라 스택이 불가능하고, 소모품과 재료만 개수가 합쳐짐.
```csharp
public void AcquireItem(Item _item, int _count = 1) //기본값 1개
{
    if(Item.ItemType.Equipment != _item.itemType) //장비 빼고 개수 추가
    {
        // ...
    }
    if (!Slot.pMemory)
    {
        // ...
    }
    else if (Slot.pMemory)
    {
        // ...
    }
}
```
[`Inventory.cs` L74-107 ↗](https://github.com/hyeon0316/Project-Code-Repository/blob/main/2021-GstarProject/Scripts/Inventory/Inventory.cs#L74-L107)

**4. 장착 해제된 장비가 원래 자리로 복귀**

장비를 장착하면 인벤토리 슬롯이 비고 기존 장착 장비가 되돌아오는데, 획득 로직은 첫 번째 빈 슬롯을 찾음.
장착 직전에 슬롯 인덱스를 기억해, 교체된 장비가 방금 비운 자리로 돌아오게 함.

```csharp
//Slot.UseItem — 장착 직전 자리 기억
pMemory = true;
for (int i = 0; i < slots.Length; i++)
{
    if (slots[i].item != null && slots[i].item.Equals(item))
    {
        pNumber = i;
        break;
    }
}

//Inventory.AcquireItem — 되돌아올 때
else if (Slot.pMemory)
{
    slots[Slot.pNumber].AddItem(_item, _count);
    Slot.pMemory = false;
    return;
}
```

- 개선점

| 항목 | 문제 | 개선 방향 |
|---|---|---|
| `Slot` 단일 클래스 378줄 | UI 표시·데이터 보유·교환 규칙을 모두 담당 | 데이터와 뷰를 분리, 슬롯은 표시와 입력만 담당 |
| 드롭 영역이 하드코딩 좌표 | `position.x > 1390 && < 1830` 형태라 해상도가 바뀌면 판정이 깨지고, 같은 조건식이 `OnEndDrag` 안에 4회 중복 | `RectTransformUtility.RectangleContainsScreenPoint` + 영역 리스트 순회 |
| `static pMemory` / `pNumber` | 전역 상태라 다른 획득 경로(퀘스트 보상 등)가 기억된 자리를 가로챌 수 있음 | 인자로 전달하거나, 장착을 제거+추가가 아닌 교체 단일 연산으로 처리 |

<sub>[↑ 목차](#toc)</sub>
