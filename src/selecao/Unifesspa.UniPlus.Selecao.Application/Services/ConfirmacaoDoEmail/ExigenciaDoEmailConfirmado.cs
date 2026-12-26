namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using System.Text.Json;

using Convocacoes;

using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Com a confirmação obrigatória, o formulário só é enviado com o endereço informado já confirmado nesta convocação
/// (UNI-REQ-0667).
/// </summary>
public sealed class ExigenciaDoEmailConfirmado(
    IConfirmacaoDoEmailDaBancaRepository confirmacoes, IOptions<ConfirmacaoDoEmailDaBancaOptions> opcoes)
{
    private const string Orientacao = "Confirme o endereço antes de enviar: peça o código e digite o que chegar nele.";

    internal async Task<IReadOnlyList<FieldError>> RecusasAsync(
        FormularioDeUmaConvocacao pedido, RespostasDoEnvio respostas, AvaliacaoFormulario formulario, CancellationToken cancellationToken)
    {
        if (EnderecoAExigir(pedido, respostas, formulario) is not { } endereco)
        {
            return [];
        }

        CodigosDoEmailDaConvocacao codigos = new(await confirmacoes
            .ListarDaConvocacaoAsync(pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false));

        return codigos.EstaConfirmado(endereco)
            ? []
            : [new FieldError(EnderecoDoGmail.CodigoDoDado, new DomainError(PreenchimentoDaConvocacaoErrorCodes.EmailNaoConfirmado, Orientacao))];
    }

    // Só se exige a confirmação do endereço que o formulário mostra e que nenhuma outra conferência recusou.
    private string? EnderecoAExigir(FormularioDeUmaConvocacao pedido, RespostasDoEnvio respostas, AvaliacaoFormulario formulario)
    {
        if (opcoes.Value.Pedido() != PedidoDeConfirmacaoDoEmail.Obrigatorio || !Mostrado(pedido, formulario)
            || respostas.Recusas.Any(static r => string.Equals(r.Field, EnderecoDoGmail.CodigoDoDado, StringComparison.Ordinal)))
        {
            return null;
        }

        return respostas.Mesclado.Respostas.TryGetValue(EnderecoDoGmail.CodigoDoDado, out JsonElement resposta)
            && resposta.ValueKind == JsonValueKind.String && EnderecoDoGmail.Ler(resposta.GetString()) is not null
                ? resposta.GetString()
                : null;
    }

    private static bool Mostrado(FormularioDeUmaConvocacao pedido, AvaliacaoFormulario formulario) =>
        LeituraDaConfirmacaoDoEmail.PedeOEndereco(pedido) && formulario.Itens.Any(static item =>
            item.Visivel == Ternario.Verdadeiro
            && string.Equals(item.DadoCodigo, EnderecoDoGmail.CodigoDoDado, StringComparison.Ordinal));
}
