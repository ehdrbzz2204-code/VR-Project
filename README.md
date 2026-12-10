# VR Cinema

영화관에서 좌석별 스크린 시야를 비교하는 Unity VR 프로젝트입니다.

1. Unity Hub에 프로젝트를 추가하고 Unity 6000.3.22f1로 엽니다.
2. Unity Package Manager의 My Assets에서 [VR Cinema for Mobile](https://assetstore.unity.com/packages/3d/props/interior/vr-cinema-for-mobile-150120)을 `Assets/VRCinemaforMobile`에 가져옵니다. 좌석 프리팹과 일부 재질에 필요한 패키지입니다.
3. `Assets/Scenes/CinemaScene.unity`를 열어 `Basic Cinema`와 `IMAX Cinema`를 확인합니다. Play 모드에서는 카메라를 원하는 좌석 눈높이에 두어 시야를 비교할 수 있습니다.

| 상영관 | 좌석 | 스크린 |
| --- | ---: | --- |
| 일반관 | 240석 | 17 × 9.19m 평면 |
| IMAX형 | 624자리 | 26 × 18.2m 곡면 |

공개 저장소는 Asset Store 패키지 원본과 그 상세 메시를 제외합니다. 공개 씬의 IMAX 벽, 천장, 문과 조명 하우징은 자체 제작한 단순 메시로 같은 위치에 배치했습니다.
