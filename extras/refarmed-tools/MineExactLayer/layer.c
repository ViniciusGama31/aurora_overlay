// Camada Vulkan do Aurora. A inicialização acompanha a criação da instância usada pelo port.
#include <windows.h>
#include <stdint.h>
#include <string.h>

#define VK_NO_PROTOTYPES
#include <vulkan/vulkan.h>
#include <vulkan/vk_layer.h>

void mine_exact_connect(void);

// A camada sincroniza as ferramentas com a sessão do port. O conteúdo visual do painel
// é desenhado pelo WPF fora da cadeia de comandos gráficos do jogo.
// O port usa uma instância aqui. As consultas seguintes precisam ser encaminhadas ao elo abaixo desta camada.
static VkInstance running_instance;
static PFN_vkGetInstanceProcAddr next_instance;
static PFN_vkGetDeviceProcAddr next_device;
static PFN_GetPhysicalDeviceProcAddr next_physical;

// Localiza o registro de ligação entre as extensões da instância antes de delegar a criação.
static VKAPI_ATTR VkResult VKAPI_CALL forward_create_instance(const VkInstanceCreateInfo *info,
    const VkAllocationCallbacks *allocator, VkInstance *instance)
{
    const VkBaseInStructure *link = (const VkBaseInStructure *)info->pNext;
    while (link) {
        VkLayerInstanceCreateInfo *candidate = (VkLayerInstanceCreateInfo *)(uintptr_t)link;
        if (link->sType == VK_STRUCTURE_TYPE_LOADER_INSTANCE_CREATE_INFO && candidate->function == VK_LAYER_LINK_INFO) {
            VkLayerInstanceLink *next = candidate->u.pLayerInfo;
            if (!next)
                return VK_ERROR_INITIALIZATION_FAILED;
            next_instance = next->pfnNextGetInstanceProcAddr;
            next_physical = next->pfnNextGetPhysicalDeviceProcAddr;
            // Consuma apenas o elo desta camada. A próxima implementação deve receber a cadeia já avançada.
            candidate->u.pLayerInfo = next->pNext;
            PFN_vkCreateInstance create = (PFN_vkCreateInstance)next_instance(NULL, "vkCreateInstance");
            if (!create)
                return VK_ERROR_INITIALIZATION_FAILED;
            VkResult result = create(info, allocator, instance);
            // A comunicação com o painel depende da inicialização bem-sucedida da instância.
            if (result == VK_SUCCESS) {
                running_instance = *instance;
                mine_exact_connect();
            }
            return result;
        }
        link = link->pNext;
    }
    return VK_ERROR_INITIALIZATION_FAILED;
}

// A criação de dispositivo tem sua própria cadeia e seu próprio resolvedor de funções.
static VKAPI_ATTR VkResult VKAPI_CALL forward_create_device(VkPhysicalDevice physical, const VkDeviceCreateInfo *info,
    const VkAllocationCallbacks *allocator, VkDevice *device)
{
    const VkBaseInStructure *link = (const VkBaseInStructure *)info->pNext;
    while (link) {
        VkLayerDeviceCreateInfo *candidate = (VkLayerDeviceCreateInfo *)(uintptr_t)link;
        if (link->sType == VK_STRUCTURE_TYPE_LOADER_DEVICE_CREATE_INFO && candidate->function == VK_LAYER_LINK_INFO) {
            VkLayerDeviceLink *next = candidate->u.pLayerInfo;
            if (!next)
                return VK_ERROR_INITIALIZATION_FAILED;
            next_device = next->pfnNextGetDeviceProcAddr;
            // A consulta de criação do dispositivo pertence à instância já obtida. Só depois da
            // criação haverá um VkDevice válido para as demais consultas do dispositivo.
            PFN_vkCreateDevice create =
                (PFN_vkCreateDevice)next->pfnNextGetInstanceProcAddr(running_instance, "vkCreateDevice");
            candidate->u.pLayerInfo = next->pNext;
            return create ? create(physical, info, allocator, device) : VK_ERROR_INITIALIZATION_FAILED;
        }
        link = link->pNext;
    }
    return VK_ERROR_INITIALIZATION_FAILED;
}

// Preserve o resolvedor local para novas consultas e delegue os comandos do dispositivo.
static VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL device_proc(VkDevice device, const char *name)
{
    if (!strcmp(name, "vkGetDeviceProcAddr"))
        return (PFN_vkVoidFunction)device_proc;
    return next_device ? next_device(device, name) : NULL;
}

// Só as funções de inicialização e consulta têm tratamento local. As demais seguem para a próxima camada.
static VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL instance_proc(VkInstance instance, const char *name)
{
    if (!strcmp(name, "vkGetInstanceProcAddr"))
        return (PFN_vkVoidFunction)instance_proc;
    if (!strcmp(name, "vkGetDeviceProcAddr"))
        return (PFN_vkVoidFunction)device_proc;
    if (!strcmp(name, "vkCreateInstance"))
        return (PFN_vkVoidFunction)forward_create_instance;
    if (!strcmp(name, "vkCreateDevice"))
        return (PFN_vkVoidFunction)forward_create_device;
    return next_instance ? next_instance(instance, name) : NULL;
}

// A consulta física é opcional e depende do suporte oferecido pela camada seguinte.
static VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL physical_proc(VkInstance instance, const char *name)
{
    return next_physical ? next_physical(instance, name) : NULL;
}

// Ponto de entrada exportado por layer.def para combinar a versão da interface com o carregador Vulkan.
VKAPI_ATTR VkResult VKAPI_CALL vkNegotiateLoaderLayerInterfaceVersion(
    VkNegotiateLayerInterface *table)
{
    if (!table || table->sType != LAYER_NEGOTIATE_INTERFACE_STRUCT || table->loaderLayerInterfaceVersion < 2)
        return VK_ERROR_INITIALIZATION_FAILED;
    table->loaderLayerInterfaceVersion = 2;
    table->pfnGetInstanceProcAddr = instance_proc;
    table->pfnGetDeviceProcAddr = device_proc;
    table->pfnGetPhysicalDeviceProcAddr = physical_proc;
    return VK_SUCCESS;
}

// A entrada da DLL não inicia a sessão. A conexão depende de uma instância Vulkan válida
// e por isso fica em forward_create_instance, fora da inicialização do carregador.
BOOL WINAPI DllMainCRTStartup(HINSTANCE self, DWORD reason, LPVOID reserved)
{
    (void)self;
    (void)reason;
    (void)reserved;
    return TRUE;
}
