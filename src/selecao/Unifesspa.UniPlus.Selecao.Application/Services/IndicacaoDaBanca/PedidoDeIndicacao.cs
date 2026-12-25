namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O corpo do pedido de indicação e as recusas que ele tem por si, sem consultar o banco.</summary>
internal sealed record PedidoDeIndicacao(
    Guid AnaliseId, Guid BancaId, IReadOnlyList<IdentificadorDoPedido> Convocacoes, IReadOnlyList<FieldError> Recusas)
{
    internal const int MaximoDePessoas = 100;

    private static readonly ErrosDaLista ErrosDasPessoas = new(IndicacaoDaBancaErrors.NenhumaInformada(),
        IndicacaoDaBancaErrors.QuantidadeAcimaDoLimite(MaximoDePessoas), IndicacaoDaBancaErrors.Repetida());

    internal static PedidoDeIndicacao De(IndicarBancaCommand command)
    {
        ListaDeIdentificadores pessoas = ListaDeIdentificadores.De("convocacaoIds", command.ConvocacaoIds, MaximoDePessoas, ErrosDasPessoas);
        return new(command.AnaliseId ?? Guid.Empty, command.BancaId ?? Guid.Empty, pessoas.Distintos,
            [.. CamposAusentes(command), .. pessoas.Recusas]);
    }

    private static IEnumerable<FieldError> CamposAusentes(IndicarBancaCommand command)
    {
        if (command.AnaliseId is null) yield return new("analiseId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a análise."));
        if (command.BancaId is null) yield return new("bancaId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a banca."));
    }
}
