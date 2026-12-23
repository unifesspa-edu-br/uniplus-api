namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um cadastro do pedido e a posição em que aparece na lista pela primeira vez.</summary>
internal sealed record CadastroDoPedido(Guid AvaliacaoId, int Posicao)
{
    internal FieldError Recusado(DomainError erro) => new(PedidoDeAtribuicao.CampoNaPosicao(Posicao), erro);
}

/// <summary>
/// O corpo do pedido de atribuição e as recusas que ele tem por si, sem consultar o banco. A lista acima do máximo não é consultada:
/// <see cref="Cadastros"/> fica vazia.
/// </summary>
internal sealed record PedidoDeAtribuicao(IReadOnlyList<CadastroDoPedido> Cadastros, TextoSensivel? Justificativa, IReadOnlyList<FieldError> Recusas)
{
    internal const int MaximoDeCadastros = 100;
    private const string CampoDosCadastros = "avaliacaoIds";

    internal IReadOnlyList<Guid> AvaliacaoIds => [.. Cadastros.Select(static cadastro => cadastro.AvaliacaoId)];

    internal static PedidoDeAtribuicao De(AtribuirCadastrosCommand command)
    {
        IReadOnlyList<Guid> ids = command.AvaliacaoIds ?? [];
        CadastroDoPedido[] distintos = [.. ids.Select(static (id, posicao) => new CadastroDoPedido(id, posicao)).DistinctBy(static cadastro => cadastro.AvaliacaoId)];
        TextoSensivel? justificativa = Justificar(command.Justificativa);
        return new(ids.Count > MaximoDeCadastros ? [] : distintos, justificativa,
            [.. RecusasDaQuantidade(ids.Count), .. RecusasDosRepetidos(ids.Count, distintos), .. RecusasDosDemaisCampos(command.DesignacaoId, justificativa)]);
    }

    internal static string CampoNaPosicao(int posicao) => string.Create(CultureInfo.InvariantCulture, $"{CampoDosCadastros}[{posicao}]");

    private static TextoSensivel? Justificar(string? texto) =>
        texto?.Length <= TextoSensivel.TamanhoMaximoEmCaracteres && TextoSensivel.EhValido(texto) ? TextoSensivel.Criar(texto) : null;

    private static IEnumerable<FieldError> RecusasDaQuantidade(int quantidade) => quantidade switch
    {
        0 => [new(CampoDosCadastros, AvaliacaoDaConvocacaoErrors.NenhumaInformada())],
        > MaximoDeCadastros => [new(CampoDosCadastros, AvaliacaoDaConvocacaoErrors.QuantidadeAcimaDoLimite(MaximoDeCadastros))],
        _ => [],
    };

    private static IEnumerable<FieldError> RecusasDosRepetidos(int quantidade, IEnumerable<CadastroDoPedido> distintos) =>
        Enumerable.Range(0, quantidade).Except(distintos.Select(static cadastro => cadastro.Posicao))
            .Select(static posicao => new FieldError(CampoNaPosicao(posicao), AvaliacaoDaConvocacaoErrors.Repetida()));

    private static IEnumerable<FieldError> RecusasDosDemaisCampos(Guid? designacaoId, TextoSensivel? justificativa)
    {
        if (designacaoId is null) yield return new("designacaoId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a pessoa que vai receber os cadastros."));
        if (justificativa is null) yield return new("justificativa", AvaliacaoDaConvocacaoErrors.JustificativaInvalida());
    }
}
