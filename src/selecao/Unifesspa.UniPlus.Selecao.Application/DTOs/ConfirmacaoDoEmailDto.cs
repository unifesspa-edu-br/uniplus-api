namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>A confirmação do endereço da entrevista por videoconferência num formulário de convocação.</summary>
/// <param name="Situacao">A situação do endereço gravado no formulário.</param>
/// <param name="PedidoDeConfirmacao">Se o ambiente envia o código e se o envio do formulário o exige.</param>
/// <param name="UltimoPedido">O último código pedido nesta convocação.</param>
/// <param name="EnderecoSugerido">O e-mail informado na inscrição, quando é do Gmail.</param>
/// <param name="NovoCodigoAPartirDe">Quando se aceita pedir outro código; nulo quando já se aceita.</param>
/// <param name="SegundosParaNovoCodigo">O mesmo prazo, contado em segundos a partir desta resposta.</param>
/// <param name="AlteravelAte">O fim do prazo de envio do formulário.</param>
public sealed record ConfirmacaoDoEmailDto(
    string DadoCodigo,
    SituacaoDaConfirmacaoDto Situacao,
    PedidoDeConfirmacaoDto PedidoDeConfirmacao,
    PedidoDeCodigoDto? UltimoPedido,
    string? EnderecoSugerido,
    DateTimeOffset? NovoCodigoAPartirDe,
    int? SegundosParaNovoCodigo,
    DateTimeOffset? AlteravelAte);

public sealed record SituacaoDaConfirmacaoDto(string Codigo, string Rotulo);

public sealed record PedidoDeConfirmacaoDto(string Codigo, string Rotulo);

/// <param name="SegundosParaVencer">O prazo para digitar o código, contado em segundos a partir desta resposta; zero depois de vencido.</param>
public sealed record PedidoDeCodigoDto(
    string Endereco, bool Confirmado, DateTimeOffset VenceEm, int SegundosParaVencer, int TentativasRestantes);

public sealed record PedirCodigoDoEmailRequest(string? Endereco)
{
    // O endereço não vai para o registro, que imprime os argumentos da ação.
    public override string ToString() => nameof(PedirCodigoDoEmailRequest);
}

public sealed record ConfirmarEmailRequest(string? Codigo)
{
    // O código não vai para o registro, que imprime os argumentos da ação.
    public override string ToString() => nameof(ConfirmarEmailRequest);
}
