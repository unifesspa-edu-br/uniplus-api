namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere a coerência entre os blocos lidos do envelope, pelas mesmas conferências que a escrita e a
/// publicação aplicam, e monta o <see cref="EnvelopeReidratado"/>. Um envelope adulterado que passe
/// pela leitura de cada bloco mas contradiga outro bloco é recusado como malformado, nunca reidratado
/// como se fosse íntegro.
/// </summary>
internal static class CoerenciaEntreBlocos
{
    /// <summary>
    /// Confere os blocos entre si e monta o envelope reidratado.
    /// </summary>
    /// <param name="blocos">Os blocos já lidos.</param>
    /// <param name="versao">A versão congelada de onde o envelope saiu.</param>
    /// <param name="payload">O objeto canônico, para comparar os blocos derivados com o congelado.</param>
    /// <returns>O envelope reidratado, ou a primeira incoerência.</returns>
    internal static Result<EnvelopeReidratado> Conferir(BlocosDoEnvelope blocos, VersaoConfiguracao versao, JsonObject payload)
    {
        IReadOnlyList<RegraDeComprovacao> todasAsRegras = [.. blocos.RegrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())];
        if (PrimeiraIncoerencia(blocos, versao, payload, todasAsRegras) is { } incoerencia)
        {
            return Result<EnvelopeReidratado>.Failure(incoerencia);
        }

        IReadOnlyList<DadoColetado> itensEDeGrupos = [.. blocos.Coleta.DadosColetados, .. blocos.Coleta.GruposColetados.SelectMany(static g => g.Subitens)];
        Result<IReadOnlyList<OpcaoDoDado>> opcoesDeclaradas =
            LeituraDosValoresDeDominio.ReconstruirOpcoesDeclaradas(itensEDeGrupos, blocos.Coleta.ValoresSelecionaveis);
        return opcoesDeclaradas.IsFailure
            ? Result<EnvelopeReidratado>.Failure(opcoesDeclaradas.Error!)
            : Result<EnvelopeReidratado>.Success(Montar(blocos, todasAsRegras, itensEDeGrupos, opcoesDeclaradas.Value!));
    }

    private static DomainError? PrimeiraIncoerencia(
        BlocosDoEnvelope blocos, VersaoConfiguracao versao, JsonObject payload, IReadOnlyList<RegraDeComprovacao> todasAsRegras)
    {
        return ItensForaDosFormularios(blocos.Documentos.Formularios, blocos.Coleta.DadosColetados, blocos.Coleta.GruposColetados)
            ?? LeituraDaRetificacao.VerificarCoerenciaComAVersao(versao, blocos.Configuracao.HashDocumento, blocos.Retificacao)
            ?? VinculoOuRepeticaoInvalidos(blocos, todasAsRegras)
            ?? LeituraDaDerivacao.ValidarBlocoDeDadosEDerivacao(
                new BlocoDeDadosEDerivacao(blocos.Coleta.DadosColetados, blocos.Coleta.GruposColetados, blocos.Coleta.RegrasDerivacao, blocos.Coleta.VersaoInterpretador),
                blocos.Documentos.DocumentosExigidos,
                blocos.Documentos.Formularios,
                blocos.Documentos.TermosExigidos,
                blocos.Configuracao.Distribuicao,
                payload)
            ?? CitacoesOuEnemInvalidos(blocos, OrigemDoPayload(payload))
            ?? ImportacaoForaDoCronograma(blocos.Configuracao.ImportacaoDoResultado, blocos.Configuracao.CronogramaFases);
    }

    // Onde cada documento é coletado só significa alguma coisa contra o cronograma e as etapas repostas ao
    // lado dele, e a repetição por entidade nomeia um grupo dos formulários repostos, pela mesma conferência
    // da escrita. Sem elas, uma exigência apontando para fase ou etapa que o envelope não repõe atravessa a
    // leitura e morre na chave estrangeira.
    private static DomainError? VinculoOuRepeticaoInvalidos(BlocosDoEnvelope blocos, IReadOnlyList<RegraDeComprovacao> todasAsRegras) =>
        PrimeiroVinculoInvalido(blocos)
        ?? ExigenciaEmFormularioInvalido(blocos.Documentos.DocumentosExigidos, blocos.Documentos.Formularios)
        ?? ValidadorRepeticaoPorGrupo.PrimeiraSemGrupo(todasAsRegras, blocos.Coleta.GruposColetados)
        ?? (ConferenciaDaExigenciaDeEnvio.Conferir(blocos.Documentos.DocumentosExigidos, todasAsRegras, blocos.Configuracao.CronogramaFases) is [var envio, ..] ? envio.Error : null);

    private static DomainError? PrimeiroVinculoInvalido(BlocosDoEnvelope blocos) =>
        ValidadorVinculoDaExigencia.RecusasDosVinculos(blocos.Documentos.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", blocos.Documentos.DocumentosExigidos.Count), blocos.Configuracao.CronogramaFases, blocos.Configuracao.Etapas) is [var primeira, ..]
            ? primeira.Error
            : null;

    // A exigência cita um formulário que o envelope repõe e que é o da fase dela, pela mesma conferência da
    // escrita e da publicação. O código lido só tem o formato conferido; sem esta checagem, um envelope de
    // hash correto reidrataria exigência em formulário inexistente ou de outra fase.
    internal static DomainError? ExigenciaEmFormularioInvalido(IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyList<FormularioProcesso> formularios) =>
        ConferenciaDasExigenciasDoFormulario.Conferir(
            formularios.Select(static formulario => formulario.Declarado),
            [.. exigencias.Select(ExigenciaDeDocumentoDoFormulario.De)],
            CaminhosDasExigencias.NaLista("exigencias", exigencias.Count)).Count > 0
            ? new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "'documentosExigidos.exigencias': uma exigência cita formulário que não está no envelope ou que é de outra fase.")
            : null;

    // A primeira fase depois da importação é fase do cronograma que o mesmo envelope repõe: sem ela, a versão reidratada declararia uma
    // fase que não existe, e a recusa do formulário obrigatório da primeira fase leria uma fase ausente.
    internal static DomainError? ImportacaoForaDoCronograma(DeclaracaoDaImportacaoDoResultado? importacao, IReadOnlyList<FaseCronograma> cronograma) =>
        importacao?.PrimeiraFaseDepoisDaImportacaoId is { } faseId && cronograma.All(fase => fase.Id != faseId)
            ? new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "'importacaoDoResultado': a primeira fase depois da importação não está no cronograma do envelope.")
            : null;

    // As regras dos itens, das seções e dos termos citam só o que o formulário delas conhece, pela mesma
    // conferência da escrita e da publicação, que inclui os dados que a oferta deriva.
    private static DomainError? CitacoesOuEnemInvalidos(BlocosDoEnvelope blocos, OrigemCandidatos origem) =>
        CitacaoInvalida(blocos) ?? EdicaoDoEnemInvalida(blocos, origem);

    private static OrigemCandidatos OrigemDoPayload(JsonObject payload) =>
        CatalogoDe<OrigemCandidatos>.TentarObter(payload["cronogramaFases"]!["origemCandidatos"]!.GetValue<string>(), out OrigemCandidatos origem)
            ? origem : default;

    private static DomainError? CitacaoInvalida(BlocosDoEnvelope blocos) =>
        Domain.ProcessosSeletivos.Formularios.CitacoesDosFormularios.CitacaoInvalidaNosFormularios(
            blocos.Configuracao.CronogramaFases,
            blocos.Documentos.Formularios,
            blocos.Coleta.DadosColetados,
            blocos.Documentos.TermosExigidos,
            DerivacoesDaOferta.Efetivas(blocos.Coleta.RegrasDerivacao, blocos.Configuracao.Distribuicao),
            blocos.Coleta.GruposColetados,
            CatalogoDosDadosCitados.Vazio with
            {
                DependenciasDosDerivados = blocos.Coleta.AgregadosDosGrupos.ToDictionary(static a => a.Codigo, static a => (IReadOnlyCollection<string>)[a.DadoDeMembro], StringComparer.Ordinal),
                DadosCalculados = [.. blocos.Coleta.DadosDerivadosCongelados.Keys],
            }) is not null
            ? new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "'dadosDosFormularios': uma citação não corresponde aos dados conhecidos pelo formulário.")
            : null;

    private static DomainError? EdicaoDoEnemInvalida(BlocosDoEnvelope blocos, OrigemCandidatos origem) =>
        Domain.ProcessosSeletivos.Formularios.PendenciasDosFormularios.EdicaoDoEnemSemClassificacaoEnem(
            [.. blocos.Coleta.DadosColetados, .. blocos.Coleta.GruposColetados.SelectMany(static g => g.Subitens)], origem, blocos.Configuracao.Classificacao) is not null
            ? new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "'dadosDosFormularios': a edição do ENEM exige classificação pelo ENEM.")
            : null;

    private static EnvelopeReidratado Montar(
        BlocosDoEnvelope blocos, IReadOnlyList<RegraDeComprovacao> todasAsRegras, IReadOnlyList<DadoColetado> campos, IReadOnlyList<OpcaoDoDado> opcoesDeclaradas)
    {
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDoEnvelope.Montar(blocos, todasAsRegras, campos, opcoesDeclaradas);
        return new EnvelopeReidratado(
            configuracao, blocos.Configuracao.Dados!, blocos.Configuracao.HashDocumento, blocos.Publicacao.FusoHorario!,
            blocos.Retificacao, blocos.Documentos.Conformidade,
            new DadosDeCatalogoDaConfiguracaoPublicada(
                blocos.Documentos.MetadadosDadosCongelados, blocos.Coleta.ValoresSelecionaveis,
                blocos.Publicacao.CalendarioDiasUteis, blocos.Coleta.AgregadosDosGrupos,
                blocos.Coleta.ApresentacaoDosPressupostos, blocos.Coleta.TiposDeAtoCongelados, blocos.Coleta.DadosDerivadosCongelados, blocos.Documentos.ModelosDasExigencias));
    }

    /// <summary>
    /// Todo item pertence a um formulário do envelope e está numa seção dele, na ordem das seções: a
    /// mesma recusa da publicação, que nunca congela outra forma.
    /// </summary>
    private static DomainError? ItensForaDosFormularios(
        IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos)
    {
        Dictionary<Guid, FormularioProcesso> porIdentificador = formularios.ToDictionary(static f => f.Id);
        IEnumerable<(Guid? FormularioId, ItemEstrutura Item)> itensEGrupos = dados
            .Select(static f => (f.FormularioId, new ItemEstrutura(f.DadoCodigo, f.Ordem, f.PaginaCodigo)))
            .Concat(grupos.Select(static g => (g.FormularioId, g.ParaEstrutura())));
        foreach (IGrouping<Guid?, ItemEstrutura> itens in itensEGrupos.GroupBy(static p => p.FormularioId, static p => p.Item))
        {
            if (ConferirItensDoFormulario(porIdentificador, itens) is { } recusa)
            {
                return recusa;
            }
        }

        return null;
    }

    private static DomainError? ConferirItensDoFormulario(Dictionary<Guid, FormularioProcesso> porIdentificador,
        IGrouping<Guid?, ItemEstrutura> itens)
    {
        if (itens.Key is not { } identificador || !porIdentificador.TryGetValue(identificador, out FormularioProcesso? formulario))
        {
            return new DomainError(ErrosCodecEnvelope.EnvelopeMalformado,
                "'dadosDosFormularios' tem itens de um formulário que não está no envelope.");
        }
        return EstruturaFormulario.ValidarItens(formulario.Estrutura, PaginasNaoMontadas.Nenhuma, [.. itens], true) is [{ } primeiro, ..]
            ? new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "'dadosDosFormularios': os itens não correspondem à estrutura do formulário.") : null;
    }
}
