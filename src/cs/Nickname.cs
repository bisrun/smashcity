using Godot;

namespace SmashCity;

/// 처음 들어온 사람에게 권하는 닉네임을 지어낸다. 과일, 도시, 색, 동물 가운데 한 낱말에 1~99 의 수를 붙인다. 예: 딸기42
///
/// 그대로 써도 되고 고쳐 써도 된다(docs/17_account_save.md). 낱말은 모두 짧아서 수를 붙여도 SaveData.NameMax 를 넘지 않는다.
public static class Nickname
{
    private static readonly string[] Words =
    {
        // 과일
        "딸기", "사과", "망고", "복숭아", "자두", "포도", "레몬", "수박", "체리", "귤", "키위", "멜론", "살구", "앵두",
        // 도시와 동네
        "서울", "도쿄", "파리", "런던", "뉴욕", "로마", "두바이", "베이징", "잠실", "홍대", "강남", "여의도",
        // 색
        "빨강", "파랑", "노랑", "초록", "보라", "분홍", "하늘", "민트", "주황", "코랄",
        // 동물
        "고래", "수달", "판다", "여우", "참새", "고양이", "펭귄", "다람쥐",
    };

    public static int WordCount => Words.Length;

    /// rng 로 하나를 짓는다. 테스트는 씨앗을 준 rng 를 넘겨 같은 결과를 얻는다.
    public static string Make(RandomNumberGenerator rng) => Words[rng.RandiRange(0, Words.Length - 1)] + rng.RandiRange(1, 99);
}
