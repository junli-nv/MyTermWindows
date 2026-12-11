// MyTerm additions to Microsoft's MIT-licensed HwndTerminal; no VT parser changes.
public:
    HRESULT MyTermSetRules(const wchar_t* const* terms, const uint32_t* colors, const uint32_t* flags, uint32_t count, uint32_t options);
    void MyTermRefreshKeywords();
    HRESULT MyTermFind(LPCWSTR query, uint32_t flags, int* count, int* current);
    HRESULT MyTermConfigure(int history, bool brightBold);
    HRESULT MyTermConfigureMouse(int selection, int scrolling, bool disableBell);
    bool MyTermWheel(WPARAM wParam, LPARAM lParam);
    const wchar_t* MyTermSelectionText();
    void MyTermClearSelection() { _ClearSelection(); }
    void _myTermSelectionReleased(LPARAM lParam);
    void _myTermSelectLine(til::point cell);
    void _myTermSelectionStarted(til::point cell, unsigned int clicks);
    void MyTermPreferLocalDrag(bool enabled) { _myTermPreferDrag = enabled; }
    bool MyTermCanCopyOnRelease();
    bool _myTermPreferredMouse(UINT message, WPARAM keys, LPARAM position);
    void _myTermCancelDrag();
    bool _myTermDragValidLocked() const;

private:
    struct MyTermRule { std::wstring term; COLORREF color; uint32_t flags; };
    struct MyTermOriginal { int row; int column; TextAttribute attributes; };
    std::vector<MyTermRule> _myTermRules;
    std::vector<MyTermOriginal> _myTermOriginal;
    const TextBuffer* _myTermOriginalBuffer{};
    uint32_t _myTermOptions{};
    int _myTermViewportTop{ -1 };
    Search _myTermSearch;
    int _myTermSelectionMode{ 1 }, _myTermScrollMode{}, _myTermWheelRemainder{};
    bool _myTermDisableBell{ true }, _myTermMouseConfigured{}, _myTermWordSelected{}, _myTermRepeatWord{};
    std::wstring _myTermOriginalDelimiters;
    bool _myTermLogicalLineSelected{};
    til::point _myTermLineStart{}, _myTermLineEnd{};
    enum class MyTermDrag { None, Pending, Selecting, Cancelled };
    MyTermDrag _myTermDrag{ MyTermDrag::None };
    bool _myTermPreferDrag{};
    LPARAM _myTermDragPress{};
    uint64_t _myTermDragEpoch{};
    uint32_t _myTermDragMode{};
    int _myTermDragTop{};
    til::size _myTermDragGrid{}, _myTermDragFont{};

    void _myTermRestore();
    void _myTermDecorate();
public:
