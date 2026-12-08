"""Apply bounded MyTerm extensions to the pinned Microsoft Terminal source cache.

Only exact upstream input hashes or this patch's own already-patched files are
accepted. No parser/text-layout implementation is replaced.
"""
from pathlib import Path
import hashlib
import shutil
import sys

root = Path(__file__).resolve().parent
source = Path(sys.argv[1]).resolve()
checks = {
    'src/cascadia/TerminalControl/HwndTerminal.hpp': '9b081708b2bc8bae8b63b6048a51be8d969cc1313d8378676aab25dbf45a33f7',
    'src/cascadia/TerminalControl/HwndTerminal.cpp': 'bc057edbe746318ba51185e73df08bc791f4d3339f13b39c744942a28fc8f40c',
    'src/cascadia/TerminalCore/Terminal.hpp': 'dee0a164738cc2c2af043804ef9700c8069032530b879701be0796aec1877562',
    'src/cascadia/TerminalCore/Terminal.cpp': 'a9e2e70d6ecd3aa1cbb80221be1c5531884a67e840d0f65362ed4669f89d5ae6',
    'src/cascadia/TerminalControl/HwndTerminalAutomationPeer.cpp': 'c7d9262f8e33db79ec7a414ec22b8607bd17d5eef7d3c873234e08c4b5f678da',
}
originals = {}
for relative, expected in checks.items():
    path = source / relative
    backup = path.with_name(path.name + '.myterm-original')
    data = backup.read_bytes() if backup.exists() else path.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected:
        raise SystemExit('Unsupported upstream source: ' + relative)
    if not backup.exists():
        backup.write_bytes(data)
    originals[relative] = data.decode('utf-8-sig').replace('\r\n', '\n')

def replace(text, old, new, count=1):
    if text.count(old) != count:
        raise SystemExit('Upstream patch context changed: ' + old[:90])
    return text.replace(old, new)

header = originals['src/cascadia/TerminalControl/HwndTerminal.hpp']
header = replace(header, '#include "../../buffer/out/textBuffer.hpp"', '#include "../../buffer/out/textBuffer.hpp"\n#include "../../buffer/out/search.h"')
header = replace(header, 'private:\n    struct TsfDataProvider', '#include "MyTermKeywordDeclarations.inc"\nprivate:\n    struct TsfDataProvider')
cpp = originals['src/cascadia/TerminalControl/HwndTerminal.cpp']
cpp = replace(cpp, '    _terminal->ClearSelection();\n\n    RETURN_IF_FAILED(_renderEngine->SetWindowSize(windowSize));', '    _myTermRestore();\n    _terminal->ClearSelection();\n\n    RETURN_IF_FAILED(_renderEngine->SetWindowSize(windowSize));')
cpp = replace(cpp, '    dimensions->height = size.height;\n\n    return S_OK;', '    dimensions->height = size.height;\n    _myTermDecorate();\n    return S_OK;')
cpp = replace(cpp, '    _terminal->Write(data);', '    _myTermRestore();\n    _terminal->Write(data);\n    _myTermDecorate();\n    if (!_myTermRules.empty()) _renderer->TriggerRedrawAll();')
cpp = replace(cpp, '        auto& renderSettings = publicTerminal->_terminal->GetRenderSettings();', '        publicTerminal->_myTermRestore();\n        auto& renderSettings = publicTerminal->_terminal->GetRenderSettings();')
cpp += '\n#include "MyTermKeywords.inc"\n'
core = originals['src/cascadia/TerminalCore/Terminal.hpp']
core = replace(core, 'public:\n    struct TestDummyMarker', 'public:\n    bool MyTermIsAlternate() const noexcept { return _inAltBuffer(); }\n    struct TestDummyMarker')
core = replace(core, '    bool MyTermIsAlternate() const noexcept { return _inAltBuffer(); }', '    bool MyTermIsAlternate() const noexcept { return _inAltBuffer(); }\n    HRESULT MyTermSetHistory(int lines) noexcept { _scrollbackLines = std::clamp(lines, 0, 32700); if (_inAltBuffer()) { _deferredResize = _altBufferSize; return S_FALSE; } return UserResize(_mutableViewport.Dimensions()); }')
core_cpp = originals['src/cascadia/TerminalCore/Terminal.cpp']
core_cpp = replace(core_cpp, '    if (viewportSize == oldDimensions)', '    if (viewportSize == oldDimensions && (_inAltBuffer() || _mainBuffer->GetSize().Height() == std::clamp(viewportSize.height + _scrollbackLines, 1, SHRT_MAX)))')
for relative, data in [('src/cascadia/TerminalControl/HwndTerminal.hpp', header), ('src/cascadia/TerminalControl/HwndTerminal.cpp', cpp), ('src/cascadia/TerminalCore/Terminal.hpp', core), ('src/cascadia/TerminalCore/Terminal.cpp', core_cpp)]:
    (source / relative).write_text(data, encoding='utf-8')
for name in ['MyTermKeywordDeclarations.inc', 'MyTermKeywords.inc']:
    shutil.copy2(root / name, source / 'src/cascadia/TerminalControl' / name)
for name, data in [('HwndTerminal', cpp), ('HwndTerminalAutomationPeer', originals['src/cascadia/TerminalControl/HwndTerminalAutomationPeer.cpp'])]:
    data = replace(data, '#include "pch.h"', '#include "MyTermNativePch.h"')
    (source / ('src/cascadia/TerminalControl/MyTerm' + name + '.cpp')).write_text(data, encoding='utf-8')
print('Applied MyTerm keyword/search extensions to verified upstream source.')
