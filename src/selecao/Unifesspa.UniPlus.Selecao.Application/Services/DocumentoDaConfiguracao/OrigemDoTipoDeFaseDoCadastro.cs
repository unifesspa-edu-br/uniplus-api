namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O tipo de fase vivo do cadastro como a origem que a fase do cronograma congela: o id, o código e os traços que ela herda.</summary>
internal static class OrigemDoTipoDeFaseDoCadastro
{
    internal static OrigemDoTipoDeFase De(TipoFaseView tipoDeFase) => new(
        tipoDeFase.Id,
        tipoDeFase.Codigo,
        CatalogoDe<OrigemDataFase>.Obter(tipoDeFase.OrigemData),
        tipoDeFase.AgrupaEtapas,
        tipoDeFase.PermitePedidoDeReenvio,
        tipoDeFase.ColetaInscricao,
        tipoDeFase.ColetaSolicitacaoIsencao,
        tipoDeFase.OrganizadaEmChamadas)
    { Nome = tipoDeFase.Nome };
}
