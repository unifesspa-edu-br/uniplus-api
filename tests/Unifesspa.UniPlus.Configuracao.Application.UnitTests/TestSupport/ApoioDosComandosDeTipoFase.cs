namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposFase;

/// <summary>
/// Comandos completos e válidos de criação e atualização de tipo de fase, com os cinco sinalizadores
/// informados como falsos. Cada teste muda só o que exercita, com <c>with</c>.
/// </summary>
internal static class ApoioDosComandosDeTipoFase
{
    internal static CriarTipoFaseCommand Criacao(string? codigo) =>
        new(
            codigo,
            Nome: "Fase de teste",
            OrigemData: "NO_EDITAL",
            AgrupaEtapas: false,
            PermitePedidoDeReenvio: false,
            ColetaInscricao: false,
            ColetaSolicitacaoIsencao: false,
            OrganizadaEmChamadas: false);

    internal static AtualizarTipoFaseCommand Atualizacao(Guid id) =>
        new(
            id,
            Nome: "Fase de teste",
            OrigemData: "NO_EDITAL",
            AgrupaEtapas: false,
            PermitePedidoDeReenvio: false,
            ColetaInscricao: false,
            ColetaSolicitacaoIsencao: false,
            OrganizadaEmChamadas: false);
}
