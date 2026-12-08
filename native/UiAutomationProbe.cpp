// Copyright (c) MyTermWindows contributors. MIT licensed.
// Regression-only, out-of-process UIA client. No screenshots or input injection.
#include <windows.h>
#include <UIAutomation.h>
#include <wrl/client.h>
#include <string>
#include <cstdio>
using Microsoft::WRL::ComPtr;
static void Check(HRESULT hr){if(FAILED(hr))throw hr;}
int wmain(int argc,wchar_t** argv)
{
    if(argc!=4&&argc!=5)return 2;
    Check(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
    int result=0;
    try{
        const auto hwnd=reinterpret_cast<HWND>(_wcstoui64(argv[1],nullptr,10));
        ComPtr<IUIAutomation> client;Check(CoCreateInstance(__uuidof(CUIAutomation),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&client)));
        ComPtr<IUIAutomationElement> element;Check(client->ElementFromHandle(hwnd,&element));int owner{};Check(element->get_CurrentProcessId(&owner));if(owner!=_wtoi(argv[2]))throw E_ACCESSDENIED;
        ComPtr<IUIAutomationTextPattern> pattern;Check(element->GetCurrentPatternAs(UIA_TextPatternId,IID_PPV_ARGS(&pattern)));
        ComPtr<IUIAutomationTextRangeArray> ranges;Check(pattern->GetVisibleRanges(&ranges));int count{};Check(ranges->get_Length(&count));std::wstring text;
        for(int i=0;i<count;++i){
            ComPtr<IUIAutomationTextRange> range;Check(ranges->GetElement(i,&range));
            if(argc==5&&std::wstring(argv[4])==L"rows"){
                ComPtr<IUIAutomationTextRange> cursor;Check(range->Clone(&cursor));
                Check(cursor->MoveEndpointByRange(TextPatternRangeEndpoint_End,cursor.Get(),TextPatternRangeEndpoint_Start));
                for(int row=0;row<1000;++row){
                    int order{};Check(cursor->CompareEndpoints(TextPatternRangeEndpoint_Start,range.Get(),TextPatternRangeEndpoint_End,&order));if(order>=0)break;
                    ComPtr<IUIAutomationTextRange> line;Check(cursor->Clone(&line));Check(line->ExpandToEnclosingUnit(TextUnit_Line));
                    BSTR value{};Check(line->GetText(1048576,&value));std::wstring content;if(value){content.assign(value,SysStringLen(value));SysFreeString(value);}while(!content.empty()&&(content.back()==L'\r'||content.back()==L'\n'))content.pop_back();
                    text.append(content);text.push_back(L'\x1e');
                    Check(cursor->MoveEndpointByRange(TextPatternRangeEndpoint_Start,line.Get(),TextPatternRangeEndpoint_End));
                    Check(cursor->MoveEndpointByRange(TextPatternRangeEndpoint_End,cursor.Get(),TextPatternRangeEndpoint_Start));
                }
            }else{BSTR value{};Check(range->GetText(1048576,&value));if(value){text.append(value,SysStringLen(value));SysFreeString(value);}}
        }
        const auto length=WideCharToMultiByte(CP_UTF8,WC_ERR_INVALID_CHARS,text.data(),static_cast<int>(text.size()),nullptr,0,nullptr,nullptr);std::string utf8(static_cast<size_t>(length),'\0');WideCharToMultiByte(CP_UTF8,WC_ERR_INVALID_CHARS,text.data(),static_cast<int>(text.size()),utf8.data(),length,nullptr,nullptr);
        const auto file=CreateFileW(argv[3],GENERIC_WRITE,0,nullptr,CREATE_ALWAYS,FILE_ATTRIBUTE_NORMAL,nullptr);if(file==INVALID_HANDLE_VALUE)throw HRESULT_FROM_WIN32(GetLastError());DWORD written{};if(!WriteFile(file,utf8.data(),static_cast<DWORD>(utf8.size()),&written,nullptr)){const auto hr=HRESULT_FROM_WIN32(GetLastError());CloseHandle(file);throw hr;}CloseHandle(file);
    }catch(HRESULT hr){std::fprintf(stderr,"UIA visible probe failed: 0x%08lX\n",static_cast<unsigned long>(hr));result=1;}
    CoUninitialize();return result;
}
