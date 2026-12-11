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

## 영상 비교

`CinemaScene`을 열고 Play를 누르면 두 관이 동일한 영상 재생 위치를 공유합니다. 기본 영상은 한국영상자료원의 [듄: 파트 2 예고편](https://www.ysdb.kr/culture/movies/MV-2024-G3C6NB/%EB%93%84%3A%2B%ED%8C%8C%ED%8A%B82/) 스트림입니다. 재생 중 인터넷 연결이 필요합니다. `Assets/Cinema/Projection/Resources/Cinema Projection.prefab`의 Inspector에서 Stream Url을 바꿀 수 있습니다. Stream Url을 비우면 지정한 Clip을 재생합니다.

- 일반관은 16:9 1080p 샘플을 960 × 540으로 낮추고, 2.39:1로 프레임을 자르되, 듄 예고편의 한국어 자막이 있는 아래쪽을 보존합니다.
- IMAX관은 샘플의 1920 × 1080 원본과 전체 프레임을 보여줍니다. 영상에 담긴 프레임을 유지하므로 1.43:1 전체 화면을 채우려면 해당 비율의 원본이 필요합니다.
- 해상도 차이는 데모용 설정입니다. 일반관은 Inspector에서 축소 해상도와 화면비를 조정할 수 있습니다.
- 일반관 내부 폭은 22.4m입니다. 스크린은 기존 17 × 9.19m를 유지합니다.
