# Unite-Seoul-2026

Hands on profiling - Loady Dungeon (https://github.com/UnityTechnologies/LoadyDungeons)


필요한 프로그램
다음 프로그램들이 노트북에 미리 설치되어 있어야 합니다.
최신 유니티 허브
유니티 에디터 6000.5.2f1 또는 그 이상의 버전
유니티 에디터에 다음 추가 모듈도 함께 설치 필요
Android Build Support
OpenJDK
Android SDK & NDK Tools
iOS Build Support
(맥의 경우) Mac Build Support (IL2CPP)
(윈도우의 경우) Windows Build Support (IL2CPP)

빌드 준비하기
반드시 개발자용 빌드(Development Build) 설정 및 Autoconnect Profiler 옵션을 활성화하고 빌드해주세요! 


iOS의 경우 Xcode로 빌드시 미리 프로젝트에 지정되어있던 식별자를 다른 개발자 계정이 사용하고 있어 빌드가 안될 수 있습니다.
따라서 iOS 빌드를 할 경우, Bundle Identifier를 다른 사람과 중복되지 않을 아무 다른 이름으로 변경하고 빌드해주세요.

예를 들어 com.unitykorea.LoadyDungeon을 com.jj.LoadyDungeon 같은 형태로 변경하고 빌드합니다.

게임 조작 안내
시작씬인 MainMenu를 선택하고 게임을 진행합니다.
메인메뉴
게임 플레이: 게임을 시작합니다, 옵션 메뉴의 프로파일/리플레이 기록 옵션이 적용됩니다.
리플레이: 가장 최근의 세션을 다시 플레이합니다. 옵션 메뉴의 프로파일 기능이 적용됩니다.
옵션: 프로파일/리플레이 기록 등의 옵션을 토글할 수 있습니다.

레벨 플레이
일반 플레이: 리플레이 옵션이 켜져 있을 경우 플레이어의 터치 인풋이 기록됩니다. 리플레이 및 프로파일은 메인 메뉴로 나오거나 게임이 꺼질 때까지 진행됩니다.

리플레이: 리플레이가 끝날 때까지 게임이 진행되고 프로파일 역시 진행됩니다. 리플레이가 끝남과 동시에 프로파일이 끝나는 점 유의바랍니다.

상자에서 열쇠를 얻고 게이트로 이동하여 다음 스테이지로 진행합니다. 모든 스테이지 진행 완료시 메인 메뉴로 돌아옵니다.

프로파일 및 리플레이 데이터 저장 경로 (persistent path)
에디터의 경우
MacOSX: Library\Application Support\Unity Technologies\Loady Dungeons
Windows: C:\Users\(Username)\AppData\LocalLow\Unity Technologies/Loady Dungeons
모바일 빌드의 경우
iOS: /var/mobile/Containers/Data/Application/App-UUID/Documents
Android: /data/user/0/com.Company.Product/files


