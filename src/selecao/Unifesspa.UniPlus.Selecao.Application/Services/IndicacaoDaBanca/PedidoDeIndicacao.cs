namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Uma pessoa do pedido e a posição em que aparece na lista pela primeira vez.</summary>
internal sealed record PessoaDoPedido(Guid ConvocacaoId, int Posicao)
{
    internal FieldError Recusada(DomainError erro) => new(PedidoDeIndicacao.CampoNaPosicao(Posicao), erro);
}

/// <summary>O corpo do pedido de indicação e as recusas que ele tem por si, sem consultar o banco.</summary>
internal sealed record PedidoDeIndicacao(Guid AnaliseId, Guid BancaId, IReadOnlyList<PessoaDoPedido> Pessoas, IReadOnlyList<FieldError> Recusas)
{
    internal const int MaximoDePessoas = 100;
    private const string CampoDasPessoas = "convocacaoIds";

    internal static PedidoDeIndicacao De(IndicarBancaCommand command)
    {
        IReadOnlyList<Guid> ids = command.ConvocacaoIds ?? [];
        PessoaDoPedido[] distintas = [.. ids.Select(static (id, posicao) => new PessoaDoPedido(id, posicao))
            .DistinctBy(static pessoa => pessoa.ConvocacaoId)];
        return new(command.AnaliseId ?? Guid.Empty, command.BancaId ?? Guid.Empty, distintas,
            [.. CamposAusentes(command), .. RecusasDaQuantidade(ids.Count), .. RecusasDasRepetidas(ids.Count, distintas)]);
    }

    internal static string CampoNaPosicao(int posicao) => string.Create(CultureInfo.InvariantCulture, $"{CampoDasPessoas}[{posicao}]");

    private static IEnumerable<FieldError> CamposAusentes(IndicarBancaCommand command)
    {
        if (command.AnaliseId is null) yield return new("analiseId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a análise."));
        if (command.BancaId is null) yield return new("bancaId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a banca."));
    }

    private static IEnumerable<FieldError> RecusasDaQuantidade(int quantidade) => quantidade switch
    {
        0 => [new(CampoDasPessoas, IndicacaoDaBancaErrors.NenhumaInformada())],
        > MaximoDePessoas => [new(CampoDasPessoas, IndicacaoDaBancaErrors.QuantidadeAcimaDoLimite(MaximoDePessoas))],
        _ => [],
    };

    private static IEnumerable<FieldError> RecusasDasRepetidas(int quantidade, IEnumerable<PessoaDoPedido> distintas) =>
        Enumerable.Range(0, quantidade).Except(distintas.Select(static pessoa => pessoa.Posicao))
            .Select(static posicao => new FieldError(CampoNaPosicao(posicao), IndicacaoDaBancaErrors.Repetida()));
}
