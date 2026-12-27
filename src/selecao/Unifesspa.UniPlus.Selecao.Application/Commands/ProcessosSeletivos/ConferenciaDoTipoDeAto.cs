namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Confere no catálogo de Publicações, ANTES de publicar, o tipo de ato que o operador
/// declarou (ADR-0056 — leitura cross-módulo).
/// </summary>
/// <remarks>
/// <para>
/// O registro do ato recebe os atributos do tipo já conferidos, por valor: o que o catálogo recusaria tem de virar 422
/// aqui, antes de qualquer escrita.
/// </para>
/// <para>
/// A regra de fundo não é sobre rótulos, e sim sobre o que o ato FAZ: publicar e retificar
/// um Processo Seletivo <b>congelam a configuração</b> numa nova
/// <c>VersaoConfiguracao</c> (congelamento dos parâmetros na publicação, UNI-REQ-0019). Um ato que declara não congelar não pode ser o criador
/// dela — o ato diria uma coisa e a versão provaria outra. E a incoerência não ficaria
/// parada: a retificação seguinte, com um tipo congelante, seria recusada por classe
/// divergente (ADR-0103), deixando a retificação publicada sem ato.
/// </para>
/// <para>
/// Nenhum código aqui compara o código do tipo com um literal: pergunta-se ao catálogo se
/// ele congela. Acrescentar um tipo de ato continua sendo linha de cadastro (ADR-0103).
/// </para>
/// </remarks>
public sealed class ConferenciaDoTipoDeAto(ITipoAtoPublicadoReader reader)
{
    internal async Task<IReadOnlyList<FieldError>> RecusasDaReferenciaAsync(
        string? referencia, string? tipoDaAbertura, DateOnly dia, string campo, CancellationToken cancellationToken)
    {
        if (referencia is null) return [];
        Result<TipoAtoPublicadoView> vigente = await VigenteAsync(referencia, dia, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return [.. vigente.Errors.Select(erro => erro with { Field = campo })];
        return RecusasDaReferenciaVigente(referencia, tipoDaAbertura, vigente.Value!, campo);
    }

    internal static IReadOnlyList<FieldError> RecusasDaReferenciaVigente(
        string referencia, string? tipoDaAbertura, TipoAtoPublicadoView vigente, string campo)
    {
        if (!vigente.CongelaConfiguracao || tipoDaAbertura is null || referencia == tipoDaAbertura) return [];
        return [new FieldError(campo, new DomainError(ProcessoSeletivoErrorCodes.TipoDeReferenciaCongelanteDiferente,
            "O tipo de ato de referência que congela a configuração deve ser o mesmo do ato de abertura."))];
    }

    internal async Task<Result<TipoAtoPublicadoView>> CongelaConfiguracaoAsync(
        string tipoAtoCodigo,
        DateOnly diaDaPublicacao,
        CancellationToken cancellationToken)
    {
        Result<TipoAtoPublicadoView> vigente = await VigenteAsync(tipoAtoCodigo, diaDaPublicacao, cancellationToken)
            .ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return vigente;
        }

        return vigente.Value!.CongelaConfiguracao
            ? vigente
            : Result<TipoAtoPublicadoView>.Failure(new DomainError(
                "ProcessoSeletivo.TipoDeAtoNaoCongelaConfiguracao",
                "O tipo de ato não congela configuração, e publicar ou retificar um Processo Seletivo congela — o ato que cria a versão da configuração precisa ser de um tipo congelante."));
    }

    /// <summary>
    /// A versão do tipo que vigora no dia civil da publicação, no fuso institucional, ou a recusa de que não há. A
    /// data que o documento declara não escolhe o tipo.
    /// </summary>
    internal async Task<Result<TipoAtoPublicadoView>> VigenteAsync(
        string tipoAtoCodigo,
        DateOnly diaDaPublicacao,
        CancellationToken cancellationToken)
    {
        TipoAtoPublicadoView? tipo = await reader
            .ObterVigenteAsync(tipoAtoCodigo, diaDaPublicacao, cancellationToken)
            .ConfigureAwait(false);

        return tipo is null
            ? Result<TipoAtoPublicadoView>.Failure(new DomainError(
                ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente,
                $"Não há versão vigente do tipo de ato na data da publicação ({diaDaPublicacao:yyyy-MM-dd})."))
            : Result<TipoAtoPublicadoView>.Success(tipo);
    }
}
