// MyTerm additions to Microsoft's MIT-licensed HwndTerminal; no VT parser changes.
public:
    HRESULT MyTermSetRules(const wchar_t* const* terms, const uint32_t* colors, const uint32_t* flags, uint32_t count, uint32_t options);
    void MyTermRefreshKeywords();
    HRESULT MyTermFind(LPCWSTR query, uint32_t flags, int* count, int* current);
    HRESULT MyTermConfigure(int history, bool brightBold);
private:
    struct MyTermRule { std::wstring term; COLORREF color; uint32_t flags; };
    struct MyTermOriginal { int row; int column; TextAttribute attributes; };
    std::vector<MyTermRule> _myTermRules;
    std::vector<MyTermOriginal> _myTermOriginal;
    const TextBuffer* _myTermOriginalBuffer{};
    uint32_t _myTermOptions{};
    int _myTermViewportTop{ -1 };
    Search _myTermSearch;
    void _myTermRestore();
    void _myTermDecorate();
public:
