using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;


    public class TurnQueueUIManager : MonoBehaviour
    {
        public enum TurnOrderMode { RoundRobin, InitiativeTimeline }

        [Header("Wiring")]
        [SerializeField] private Transform content;           // ScrollRect/Viewport/Content
        [SerializeField] private TurnQueueItem itemPrefab;

        [Header("Behavior")]
        [SerializeField] private TurnOrderMode orderMode = TurnOrderMode.RoundRobin;
        [Tooltip("InitiativeTimeline 모드에서 속도→턴 간격 환산. 높을수록 같은 속도라도 더 빨리 다시 옴")]
        [SerializeField] private float baseTick = 100f;

        [Header("Highlight")]
        [SerializeField] private bool autoHighlightFirst = true;

        // 내부 데이터
        class Entry
        {
            public string id;
            public int speed;
            public Sprite portrait;
            public float nextTurnTime; // InitiativeTimeline에서 사용
            public TurnQueueItem view;
        }

        readonly List<Entry> _list = new(); // 화면순서 == 턴순서

        // ====== 공개 API ======

        /// <summary>
        /// (1) Add_On_Queue: 캐릭터를 큐에 추가. 중복 id면 갱신.
        /// </summary>
        public void Add_On_Queue(string id, int speed, Sprite portrait)
        {
            var exist = _list.FirstOrDefault(e => e.id == id);
            if (exist != null)
            {
                // 갱신
                exist.speed = speed;
                exist.portrait = portrait;
                if (exist.view) exist.view.Bind(id, speed, portrait);
            }
            else
            {
                var e = new Entry
                {
                    id = id,
                    speed = speed,
                    portrait = portrait,
                    nextTurnTime = 0f
                };
                // 뷰 생성
                e.view = Instantiate(itemPrefab, content);
                e.view.Bind(id, speed, portrait);
                _list.Add(e);
            }

            ReorderAll();
            RefreshUI();
        }

        /// <summary>
        /// (2) Remove_From_Queue: 캐릭터 제거
        /// </summary>
        public bool Remove_From_Queue(string id)
        {
            var idx = _list.FindIndex(e => e.id == id);
            if (idx < 0) return false;

            var e = _list[idx];
            if (e.view) Destroy(e.view.gameObject);
            _list.RemoveAt(idx);

            RefreshUI();
            return true;
        }

        /// <summary>
        /// (3) Update_Order: 해당 캐릭터의 턴 종료 처리 → 순서 갱신
        /// </summary>
        public void Update_Order(string id)
        {
            var e = _list.FirstOrDefault(x => x.id == id);
            if (e == null) return;

            switch (orderMode)
            {
                case TurnOrderMode.RoundRobin:
                    // 현재를 맨 뒤로
                    _list.Remove(e);
                    _list.Add(e);
                    break;

                case TurnOrderMode.InitiativeTimeline:
                    // 다음 턴 도착 시간 업데이트 후 재정렬
                    var tick = Mathf.Max(1f, baseTick);
                    var speed = Mathf.Max(1, e.speed + 10); // 0 or 음수 안전장치(+10은 상대적 스케일 오프셋)
                    e.nextTurnTime += tick / speed;
                    _list.Sort((a, b) =>
                    {
                        int cmp = a.nextTurnTime.CompareTo(b.nextTurnTime);
                        if (cmp != 0) return cmp;
                        // 동률이면 speed 높은 순
                        cmp = b.speed.CompareTo(a.speed);
                        if (cmp != 0) return cmp;
                        // 완전동률이면 기존 순서 유지
                        return 0;
                    });
                    break;
            }

            RefreshUI();
        }

        /// <summary>
        /// 현재 턴(=목록 첫 번째)의 캐릭터 id 반환. 없으면 null
        /// </summary>
        public string Get_CurrentId()
        {
            return _list.Count > 0 ? _list[0].id : null;
        }

        /// <summary>
        /// 임의의 캐릭터를 현재 턴으로 지정(=맨 앞으로 이동)
        /// </summary>
        public bool Set_Current(string id)
        {
            var e = _list.FirstOrDefault(x => x.id == id);
            if (e == null) return false;

            _list.Remove(e);
            _list.Insert(0, e);

            if (orderMode == TurnOrderMode.InitiativeTimeline)
            {
                // 현재로 당긴 만큼 nextTurnTime 보정(선택 구현, 단순화)
                e.nextTurnTime = _list.Count > 1 ? _list[1].nextTurnTime - 0.001f : 0f;
            }

            RefreshUI();
            return true;
        }

        /// <summary>
        /// 아이콘 교체 등 외형 갱신
        /// </summary>
        public bool Replace_Image(string id, Sprite newPortrait)
        {
            var e = _list.FirstOrDefault(x => x.id == id);
            if (e == null) return false;
            e.portrait = newPortrait;
            if (e.view) e.view.SetPortrait(newPortrait);
            return true;
        }

        /// <summary>
        /// 큐 초기화
        /// </summary>
        public void Clear_All()
        {
            foreach (var e in _list)
                if (e.view) Destroy(e.view.gameObject);
            _list.Clear();
            RefreshUI();
        }

        /// <summary>
        /// 현재 순서를 복사본으로 반환
        /// </summary>
        public IReadOnlyList<(string id, int speed)> Get_OrderSnapshot()
        {
            return _list.Select(e => (e.id, e.speed)).ToList();
        }

        /// <summary>
        /// 다음 n개 미리보기
        /// </summary>
        public List<string> PeekNext(int n)
        {
            n = Mathf.Clamp(n, 0, _list.Count);
            return _list.Take(n).Select(e => e.id).ToList();
        }

        /// <summary>
        /// 모드 변경(런타임 지원)
        /// </summary>
        public void SetMode(TurnOrderMode mode)
        {
            orderMode = mode;
            ReorderAll();
            RefreshUI();
        }

        // ====== 내부 구현 ======

        void ReorderAll()
        {
            if (orderMode == TurnOrderMode.RoundRobin)
            {
                // speed 높은 순으로 1회 정렬(시작 정렬용), 이후에는 RoundRobin
                _list.Sort((a, b) =>
                {
                    int cmp = b.speed.CompareTo(a.speed);
                    return cmp;
                });
            }
            else
            {
                // 초기 nextTurnTime 세팅(작을수록 먼저)
                float t = 0f;
                foreach (var e in _list.OrderByDescending(x => x.speed))
                {
                    var speed = Mathf.Max(1, e.speed + 10);
                    e.nextTurnTime = t;
                    t += baseTick / speed * 0.5f; // 시작 시 살짝 분산
                }
                _list.Sort((a, b) => a.nextTurnTime.CompareTo(b.nextTurnTime));
            }
        }

        void RefreshUI()
        {
            // 트랜스폼 순서 = 리스트 순서
            for (int i = 0; i < _list.Count; i++)
            {
                var e = _list[i];
                if (e.view && e.view.transform.GetSiblingIndex() != i)
                    e.view.transform.SetSiblingIndex(i);

                if (autoHighlightFirst && e.view)
                    e.view.SetCurrent(i == 0, instant:false);
            }
        }

        // === 디버그용 버튼 ===
#if UNITY_EDITOR
        [ContextMenu("DEBUG/Shuffle")]
        void DebugShuffle()
        {
            var rng = new System.Random();
            _list.Sort((a, b) => rng.Next(-1, 2));
            RefreshUI();
        }
#endif
    }
