namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;

/// <summary>
/// A consulta de conformidade legal de um processo, do gravado ou do rascunho: o dia de referência e a avaliação pelo mesmo
/// <see cref="ConferenciaDeConformidadeLegal.LevantarAsync"/> que o gate de congelamento, para que a leitura pública e a transição
/// nunca divirjam (CA-16). O tipo de processo e a origem dos candidatos chegam como valores, porque a identificação do rascunho
/// pode estar incompleta.
/// </summary>
public sealed class ConsultaDaConformidadeLegal(
    ConferenciaDeConformidadeLegal conferencia,
    IResolvedorFusoInstitucional resolvedorFuso,
    IFatoCandidatoReader fatoCandidatoReader)
{
    /// <summary>
    /// Sem data explícita, a consulta responde pelo mesmo dia que o gate de publicação usaria. A origem dos candidatos só é lida
    /// quando nenhuma fase coleta inscrição; sem ela nessa situação, a recusa é a da origem ausente.
    /// </summary>
    /// <remarks>
    /// Derivar o dia aqui, e não deixar o chamador informar, é o que impede o preflight de
    /// dizer "conforme" numa data que o comando contradiz.
    /// </remarks>
    internal Result<DateOnly> DiaDaConsulta(
        ProcessoSeletivo processo, OrigemCandidatos? origem, DateOnly? dataReferencia, DateTimeOffset? periodoInscricaoInformado) =>
        dataReferencia is { } informada
            ? Result<DateOnly>.Success(informada)
            : DiaDeReferenciaLegal(processo, origem, periodoInscricaoInformado);

    internal async Task<Result<ConformidadeLegalProcessoSeletivoDto>> AvaliarAsync(
        ProcessoSeletivo processo, string codigoDoTipoDeProcesso, DateOnly dia, CancellationToken cancellationToken)
    {
        FatosDeModalidade fatosDeModalidade = VocabularioDeFatos.ComValoresDeModalidade(
            await fatoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false));
        ConformidadeLegalLevantada levantada = await conferencia
            .LevantarAsync(processo, codigoDoTipoDeProcesso, dia, fatosDeModalidade, cancellationToken)
            .ConfigureAwait(false);

        return Result<ConformidadeLegalProcessoSeletivoDto>.Success(new ConformidadeLegalProcessoSeletivoDto(
            processo.Id, dia, RegrasProjetadas(levantada), levantada.Resultado.Avisos));
    }

    private static RegraAvaliadaDto[] RegrasProjetadas(ConformidadeLegalLevantada levantada) =>
        [.. levantada.Resultado.Regras.Select(r => RegraProjetada(r, levantada.MotivoDaInavaliabilidade(r.RegraId)))];

    /// <summary>
    /// A regra inavaliável aparece reprovada, com o motivo da inavaliabilidade no lugar do motivo do avaliador.
    /// </summary>
    private static RegraAvaliadaDto RegraProjetada(RegraAvaliada regra, string? motivoDaInavaliabilidade) =>
        new(
            regra.RegraId,
            regra.RegraCodigo,
            CodigoComRotulo<CategoriaObrigatoriedade>.De(regra.Categoria),
            regra.TipoProcessoCodigoAvaliado,
            regra.Predicado,
            regra.Aprovada && motivoDaInavaliabilidade is null,
            motivoDaInavaliabilidade ?? regra.Motivo,
            regra.BaseLegal,
            regra.AtoNormativoUrl,
            regra.PortariaInterna,
            regra.DescricaoHumana,
            regra.VigenciaInicio,
            regra.VigenciaFim,
            regra.Hash);

    /// <summary>
    /// O dia que o gate de publicação usaria, pela MESMA resolução dele: a janela da fase que
    /// coleta inscrição quando ela existe, o período informado no ato quando não existe.
    /// </summary>
    /// <remarks>
    /// Espelhar o gate é o que sustenta a garantia do CA-16/CA-17. Olhar só o cronograma deixaria
    /// o certame de importação externa — que não tem fase de coleta e informa o período — sem data,
    /// e o 422 dele sairia sem a lista de regras reprovadas.
    /// </remarks>
    private Result<DateOnly> DiaDeReferenciaLegal(
        ProcessoSeletivo processo, OrigemCandidatos? origem, DateTimeOffset? periodoInscricaoInformado)
    {
        Result<DateTimeOffset> inicio = InicioDoPeriodoDeInscricao(processo, origem, periodoInscricaoInformado);

        return inicio.IsFailure
            ? Result<DateOnly>.ValidationFailure(inicio.Errors)
            : Result<DateOnly>.Success(DiaNoFusoInstitucional(inicio.Value!));
    }

    private static Result<DateTimeOffset> InicioDoPeriodoDeInscricao(
        ProcessoSeletivo processo, OrigemCandidatos? origem, DateTimeOffset? periodoInscricaoInformado)
    {
        FaseCronograma? ancora = ReferenciaTemporalDosFatos.FaseQueAncoraOPeriodoDeInscricao(processo.Declaracao());

        return ancora is null
            ? InicioDoPeriodoSemFaseDeColeta(processo, origem, periodoInscricaoInformado)
            : InicioDaJanelaDaFase(ancora);
    }

    private static Result<DateTimeOffset> InicioDoPeriodoSemFaseDeColeta(
        ProcessoSeletivo processo, OrigemCandidatos? origem, DateTimeOffset? periodoInscricaoInformado) =>
        origem is { } declarada
            ? InicioSemFaseDeColeta(declarada, periodoInscricaoInformado)
            : Result<DateTimeOffset>.ValidationFailure(IdentificacaoNaConformidadeLegal.RecusasDaOrigemDosCandidatos(processo.Declaracao()));

    /// <summary>
    /// Não havendo de onde tirar o dia, a recusa nomeia QUAL das pendências o rascunho tem, e
    /// não uma ausência genérica — com os MESMOS códigos que o gate usaria, e na MESMA ordem em
    /// que o gate os emitiria.
    /// </summary>
    /// <remarks>
    /// A ordem não é detalhe de apresentação: quem coleta inscrição pelo sistema e não tem fase
    /// que a colete precisa CRIAR A FASE, não informar período no ato.
    /// <see cref="ProcessoSeletivo.AvaliarConformidade"/>, que a publicação consulta primeiro,
    /// recusa isso com <c>InscricaoPropriaSemFaseDeColeta</c> antes de a resolução do período ser
    /// sequer consultada, e mandar esse operador para o campo de período o levaria ao lugar
    /// errado. Só então, para o certame de origem importada, vem
    /// <c>PeriodoInscricaoObrigatorioSemFaseDeColeta</c>, o que
    /// <see cref="Commands.ProcessosSeletivos.ResolucaoDoPeriodoDeInscricao"/> devolve. Quem
    /// consome isto é o preflight da tela de Revisão, que precisa dizer ao operador o que
    /// informar — e a recusa que sai primeiro é a que o orienta.
    /// </remarks>
    private static Result<DateTimeOffset> InicioSemFaseDeColeta(
        OrigemCandidatos origem, DateTimeOffset? periodoInscricaoInformado)
    {
        if (origem == OrigemCandidatos.InscricaoPropria)
        {
            return Result<DateTimeOffset>.Failure(new DomainError(
                "ProcessoSeletivo.InscricaoPropriaSemFaseDeColeta",
                "A origem dos candidatos é inscrição própria, e nenhuma fase do cronograma coleta inscrição."));
        }

        return periodoInscricaoInformado is { } informado
            ? Result<DateTimeOffset>.Success(informado)
            : Result<DateTimeOffset>.Failure(new DomainError(
                "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta",
                "O processo não tem fase do cronograma que colete inscrição, então o período de inscrição precisa ser informado na publicação."));
    }

    /// <summary>
    /// Janela MEIO-ABERTA também recusa: o predicado do gate é <c>Inicio is null || Fim is null</c>
    /// (<c>ProcessoSeletivo.FaseQueColetaInscricaoSemJanela</c>).
    /// </summary>
    /// <remarks>
    /// Olhar só o <c>Inicio</c> deixaria a consulta responder 200 para um rascunho que a
    /// publicação recusa — a divergência exata que este handler existe para não ter.
    /// </remarks>
    private static Result<DateTimeOffset> InicioDaJanelaDaFase(FaseCronograma fase) =>
        fase.Inicio is { } inicio && fase.Fim is not null
            ? Result<DateTimeOffset>.Success(inicio)
            : Result<DateTimeOffset>.Failure(
                RecusasDaJanelaDaInscricao.FaseQueColetaInscricaoSemJanela(fase.Citacao));

    /// <summary>
    /// Zona irresolvível é defeito de instalação, e os gates de publicação a mapeiam para 500.
    /// </summary>
    /// <remarks>
    /// Recusar aqui como pendência do rascunho viraria 422 — a consulta pediria ao operador que
    /// informasse algo que não resolve nada, e esconderia a falha de configuração que ela
    /// deveria justamente antecipar.
    /// </remarks>
    /// <exception cref="InvalidOperationException">O fuso institucional não pôde ser resolvido.</exception>
    private DateOnly DiaNoFusoInstitucional(DateTimeOffset instante)
    {
        Result<TimeZoneInfo> fuso = resolvedorFuso.Resolver();
        if (fuso.IsFailure)
        {
            throw new InvalidOperationException(fuso.Error!.Message);
        }

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, fuso.Value!).DateTime);
    }
}
