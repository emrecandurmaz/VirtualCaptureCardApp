#include <wdm.h>
#include <initguid.h>
#include <windef.h>
#include <ks.h>
#include <ksmedia.h>

#define D_X 1280
#define D_Y 720

NTSTATUS PinIntersectHandler(
    _In_ PVOID Context,
    _In_ PIRP Irp,
    _In_ PKSP_PIN Pin,
    _In_ PKSDATARANGE DataRange,
    _In_ PKSDATARANGE MatchingDataRange,
    _In_ ULONG DataBufferSize,
    _Out_opt_ PVOID Data,
    _Out_ PULONG DataSize
) {
    UNREFERENCED_PARAMETER(Context);
    UNREFERENCED_PARAMETER(Irp);
    UNREFERENCED_PARAMETER(Pin);
    UNREFERENCED_PARAMETER(MatchingDataRange);

    const ULONG requiredSize = sizeof(KS_DATAFORMAT_VIDEOINFOHEADER);
    *DataSize = requiredSize;

    if (DataBufferSize == 0) return STATUS_BUFFER_OVERFLOW;
    if (DataBufferSize < requiredSize) return STATUS_BUFFER_TOO_SMALL;

    PKS_DATARANGE_VIDEO callerRange = reinterpret_cast<PKS_DATARANGE_VIDEO>(DataRange);
    PKS_DATAFORMAT_VIDEOINFOHEADER outFormat = reinterpret_cast<PKS_DATAFORMAT_VIDEOINFOHEADER>(Data);

    RtlCopyMemory(&outFormat->DataFormat, &callerRange->DataRange, sizeof(KSDATAFORMAT));
    outFormat->DataFormat.FormatSize = requiredSize;
    RtlCopyMemory(&outFormat->VideoInfoHeader, &callerRange->VideoInfoHeader, sizeof(KS_VIDEOINFOHEADER));

    return STATUS_SUCCESS;
}

const KS_DATARANGE_VIDEO FormatRGB24_720p = {
    {
        sizeof(KS_DATARANGE_VIDEO),
        0,
        D_X * D_Y * 3,
        0,
        STATICGUIDOF(KSDATAFORMAT_TYPE_VIDEO),
        { 0xe436eb7d, 0x524f, 0x11ce, { 0x9f, 0x53, 0x00, 0x20, 0xaf, 0x0b, 0xa7, 0x70 } },
        STATICGUIDOF(KSDATAFORMAT_SPECIFIER_VIDEOINFO)
    },
    TRUE,
    FALSE,
    0,
    0,
    {
        STATICGUIDOF(KSDATAFORMAT_SPECIFIER_VIDEOINFO),
        KS_AnalogVideo_None,
        D_X, D_Y,
        D_X, D_Y,
        D_X, D_Y,
        1, 1,
        1, 1,
        D_X, D_Y,
        1, 1,
        0, 0,
        0, 0,
        333333,
        333333,
        D_X * D_Y * 3 * 30,
        D_X * D_Y * 3 * 30
    },
    {
        { 0, 0, D_X, D_Y },
        { 0, 0, D_X, D_Y },
        D_X * D_Y * 3 * 30,
        0,
        333333,
        {
            sizeof(KS_BITMAPINFOHEADER),
            D_X,
            D_Y,
            1,
            24,
            KS_BI_RGB,
            D_X * D_Y * 3,
            0, 0, 0, 0
        }
    }
};

const PKSDATARANGE PinDataRanges[] = {
    (PKSDATARANGE)&FormatRGB24_720p
};

const KSPIN_DESCRIPTOR_EX CapturePinDescriptors[] = {
    {
        nullptr,
        nullptr,
        {
            0, nullptr,
            0, nullptr,
            SIZEOF_ARRAY(PinDataRanges),
            PinDataRanges,
            KSPIN_DATAFLOW_OUT,
            KSPIN_COMMUNICATION_BOTH,
            &PINNAME_VIDEO_CAPTURE,
            &PINNAME_VIDEO_CAPTURE,
            0
        },
        KSPIN_FLAG_PROCESS_IN_RUN_STATE_ONLY,
        1,
        1,
        nullptr,
        PinIntersectHandler
    }
};

const GUID CaptureCategories[] = {
    STATICGUIDOF(KSCATEGORY_CAPTURE),
    STATICGUIDOF(KSCATEGORY_VIDEO)
};

DEFINE_KSFILTER_DESCRIPTOR(CaptureFilterDescriptor) {
    nullptr,
    nullptr,
    KSFILTER_DESCRIPTOR_VERSION,
    0,
    &KSNAME_Filter,
    DEFINE_KSFILTER_PIN_DESCRIPTORS(CapturePinDescriptors),
    DEFINE_KSFILTER_CATEGORIES(CaptureCategories),
    DEFINE_KSFILTER_NODE_DESCRIPTORS_NULL,
    DEFINE_KSFILTER_DEFAULT_CONNECTIONS,
    nullptr
};

DEFINE_KSFILTER_DESCRIPTOR_TABLE(FilterDescriptors) {
    &CaptureFilterDescriptor
};

const KSDEVICE_DESCRIPTOR CaptureDeviceDescriptor = {
    nullptr,
    SIZEOF_ARRAY(FilterDescriptors),
    FilterDescriptors,
    KSDEVICE_DESCRIPTOR_VERSION
};

extern "C" DRIVER_INITIALIZE DriverEntry;

extern "C" NTSTATUS DriverEntry(
    _In_ PDRIVER_OBJECT DriverObject,
    _In_ PUNICODE_STRING RegistryPath
) {
    return KsInitializeDriver(DriverObject, RegistryPath, &CaptureDeviceDescriptor);
}