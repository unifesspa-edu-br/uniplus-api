namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê os dados da sessão que o pedido traz e recusa os obrigatórios que ele não informa.</summary>
internal static class LeituraDosDadosDaSessao
{
    internal static SessaoPedida Ler(DadosDaSessaoNoPedido dados) =>
        new(new JanelaDeTempo(dados.Inicio, dados.Termino), dados.Local);

    internal static IEnumerable<FieldError> Ausentes(DadosDaSessaoNoPedido dados)
    {
        if (dados.Inicio is null) yield return Obrigatorio("inicio", "Informe o início da sessão.");
        if (dados.Termino is null) yield return Obrigatorio("termino", "Informe o término da sessão.");
    }

    internal static FieldError Obrigatorio(string campo, string mensagem) => new(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem));
}
