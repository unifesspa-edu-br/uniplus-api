namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a conferência do cálculo de um documento do resultado concluiu.</summary>
/// <param name="Item">O item do edital no ciclo atual; nulo quando o sistema não calcula o resultado dele.</param>
/// <param name="Calculo">O cálculo lido por inteiro; nulo quando não há um atual e concluído.</param>
/// <param name="Recusas">O que impede gerar o documento, na ordem em que é informado, só com quantidades.</param>
internal sealed record CalculoDoDocumentoConferido(
    OcorrenciaDoItemDoEdital? Item, CalculoDaClassificacao? Calculo, IReadOnlyList<DomainError> Recusas)
{
    /// <summary>O último cálculo registrado para o item no ciclo, mesmo que não possa ser usado; nulo quando não há ou não foi procurado.</summary>
    internal Guid? UltimoCalculoId { get; init; }
}

/// <summary>Confere se o documento do resultado de um item do edital pode sair do último cálculo da classificação registrado para ele.</summary>
/// <remarks>Não autoriza e não trava: quem chama decide a permissão antes.</remarks>
public sealed class ConferenciaDoCalculoDoDocumento(
    LeituraDaOcorrenciaDoItem ocorrencias, ConferenciaDoUltimoCalculo doUltimo, LeituraDosDadosDoDocumento leitura)
{
    private const int PlanilhasPorAnexo = 1;

    /// <param name="produtoId">O item, na versão vigente.</param>
    /// <returns>O que foi conferido, ou a falha da leitura do ciclo do item.</returns>
    internal async Task<Result<CalculoDoDocumentoConferido>> ConferirAsync(
        Guid processoId, Guid produtoId, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ExigenciaDoCalculoNaPublicacao exigencia = ConferenciaDaExigenciaDoCalculo.Conferir(vigente.Configuracao, produtoId);
        if (!exigencia.CalculoExigido)
            return Result<CalculoDoDocumentoConferido>.Success(new(null, null, SemCalculoNoSistema(exigencia, vigente.Configuracao, produtoId)));
        Result<OcorrenciaDoItemDoEdital> item = await ocorrencias.LerAsync(processoId, produtoId, vigente, cancellationToken).ConfigureAwait(false);
        return item.IsFailure
            ? Result<CalculoDoDocumentoConferido>.Failure(item.Error!)
            : Result<CalculoDoDocumentoConferido>.Success(
                await DoUltimoAsync(item.Value!, produtoId, vigente, instante, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Por que o resultado de um item cujo cálculo a publicação não exige não sai de um cálculo do sistema.</summary>
    /// <remarks>O documento sempre sai de um cálculo: o que a publicação dispensa de calcular não tem documento.</remarks>
    internal static IReadOnlyList<DomainError> SemCalculoNoSistema(
        ExigenciaDoCalculoNaPublicacao exigencia, ConfiguracaoPublicada configuracao, Guid produtoId)
    {
        if (exigencia.Recusas.Count > 0)
            return exigencia.Recusas;
        return CausasQueImpedemOCalculo.DecideAClassificacao(configuracao, produtoId)
            ? [
                .. CausasQueImpedemOCalculo.DaClassificacaoImportada(configuracao), .. CausasQueImpedemOCalculo.DasRegras(configuracao),
                .. CausasQueImpedemOCalculo.DaHomologacao(configuracao),
            ]
            : [.. CausasQueImpedemOCalculo.DoItem(configuracao, produtoId)];
    }

    private async Task<CalculoDoDocumentoConferido> DoUltimoAsync(
        OcorrenciaDoItemDoEdital item, Guid produtoId, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        CalculoNaPublicacaoConferido conferido = await doUltimo
            .ConferirAsync(item, produtoId, vigente, instante, cancellationToken).ConfigureAwait(false);
        DomainError[] recusas = [.. conferido.Recusas.Select(static recusa => recusa.Error)];
        // O cálculo que falta, está desatualizado ou não chegou ao fim será refeito: não se conta quantos arquivos ele daria.
        if (conferido.Calculo is not { } atual)
            return new(item, null, recusas) { UltimoCalculoId = conferido.UltimoCalculoId };
        CalculoDaClassificacao calculo = await leitura.LerCalculoAsync(item, atual.CalculoId, cancellationToken).ConfigureAwait(false);
        return new(item, calculo, RecusaPorAnexosDemais(calculo) is { } anexosDemais ? [.. recusas, anexosDemais] : recusas)
        {
            UltimoCalculoId = conferido.UltimoCalculoId,
        };
    }

    private static DomainError? RecusaPorAnexosDemais(CalculoDaClassificacao calculo)
    {
        ParticipacaoNoCalculo[] participacoes = [.. calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes)];
        int classificacao = ArquivosDoAnexo(participacoes.Length, DivisaoDoAnexo.LinhasDaClassificacaoPorArquivo);
        int listaDeEspera = ArquivosDoAnexo(
            participacoes.Sum(static participacao => participacao.Colocacoes.Count), DivisaoDoAnexo.LinhasDaListaDeEsperaPorArquivo);
        return classificacao + listaDeEspera <= PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos
            ? null
            : new(PublicacaoDoResultadoErrorCodes.DocumentoComAnexosDemais,
                $"O documento teria {classificacao + listaDeEspera} arquivos ({classificacao} do Anexo I e {listaDeEspera} do Anexo II), "
                + $"e um ato aceita no máximo {PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos} anexos. Nada foi gerado. "
                + "Avise a equipe do sistema: não há o que corrigir na classificação.");
    }

    // Cada anexo sai nos PDFs em que é dividido e numa planilha, e cada arquivo é um anexo do ato.
    private static int ArquivosDoAnexo(int linhas, int linhasPorPdf) =>
        DivisaoDoAnexo.QuantidadeDeArquivos(linhas, linhasPorPdf) + PlanilhasPorAnexo;
}
