namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Lê os registros de presença do pedido e as recusas que ele tem por si, sem consultar o banco.</summary>
internal static class PresencasNoPedido
{
    internal const int Maximo = 100;

    /// <summary>Quando a quantidade é recusada, nenhum registro é conferido.</summary>
    internal static PresencasPedidas Ler(RegistrarPresencasCommand command) => Ler(command.Registros, command.JustificativaDaCorrecao);

    internal static PresencasPedidas Ler(IReadOnlyList<PresencaInformada>? registros, string? justificativa)
    {
        IReadOnlyList<PresencaInformada> informadas = registros ?? [];
        FieldError[] daQuantidade = [.. DaQuantidade(informadas.Count)];
        IReadOnlyList<PresencaInformada> aConferir = daQuantidade.Length == 0 ? informadas : [];
        return new(
            [.. aConferir.Select(static informada => new PresencaPedida(informada.ParticipacaoId, Situacao(informada), informada.MotivoId))],
            !string.IsNullOrWhiteSpace(justificativa),
            [.. daQuantidade, .. aConferir.SelectMany(DoRegistro), .. TextoDigitadoNoPedido.Recusas(justificativa, "justificativaDaCorrecao", "a justificativa")]);
    }

    private static IEnumerable<FieldError> DaQuantidade(int quantidade) => quantidade switch
    {
        0 => [Recusa("registros", CodigosDeValidacao.Obrigatorio, "Informe a presença ou a falta de ao menos uma pessoa.")],
        > Maximo => [Recusa("registros", CodigosDeValidacao.Tamanho, $"Informe até {Maximo} pessoas em cada pedido.")],
        _ => [],
    };

    private static IEnumerable<FieldError> DoRegistro(PresencaInformada informada, int posicao)
    {
        if (informada.ParticipacaoId is null)
        {
            yield return Recusa($"registros[{posicao}].participacaoId", CodigosDeValidacao.Obrigatorio, "Informe a participação da pessoa.");
        }

        if (string.IsNullOrWhiteSpace(informada.Situacao))
        {
            yield return Recusa($"registros[{posicao}].situacao", CodigosDeValidacao.Obrigatorio, "Informe se a pessoa compareceu ou faltou.");
        }
        else if (Situacao(informada) is null)
        {
            yield return Recusa($"registros[{posicao}].situacao", CodigosDeValidacao.Formato, "Informe a situação como PRESENTE ou FALTA.");
        }
    }

    private static SituacaoDaPresenca? Situacao(PresencaInformada informada) =>
        CatalogoDe<SituacaoDaPresenca>.TentarObter(informada.Situacao, out SituacaoDaPresenca situacao) ? situacao : null;

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
