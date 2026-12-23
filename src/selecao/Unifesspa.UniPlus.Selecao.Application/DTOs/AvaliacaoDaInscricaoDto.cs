namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;
using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Services;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// O que o candidato consulta enquanto preenche, sem gravar nada (ADR-0143): as respostas como estão
/// na tela e as ocorrências dos grupos. O campo ou grupo ausente vale o que a inscrição já gravou.
/// <see cref="OfertaCursoId"/> é a oferta de curso que o candidato tem no seletor, ainda sem salvar: a
/// avaliação lê as modalidades e as regras dessa oferta. Nula ou ausente, nenhuma oferta está escolhida
/// — a mesma leitura do salvar, que grava a oferta nula —, nunca a gravada na inscrição; uma oferta que
/// o processo não conhece não é recusada aqui — o envio e o rascunho a recusam — e a avaliação trata
/// como se nenhuma tivesse sido escolhida. <see cref="OfertaCursoSegundaOpcaoId"/> é a 2ª opção, com a
/// mesma leitura: nula ou ausente, não há 2ª opção.
/// </summary>
public sealed record AvaliacaoDaInscricaoRequest(
    IReadOnlyDictionary<string, JsonElement>? Respostas = null,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? Grupos = null,
    Guid? OfertaCursoId = null,
    Guid? OfertaCursoSegundaOpcaoId = null);

/// <summary>
/// A avaliação da inscrição diante das respostas do candidato: as modalidades em que ele concorre e os
/// documentos que o edital exige dele, por fase. <see cref="Modalidades"/> são as da 1ª opção de curso e
/// <see cref="ModalidadesSegundaOpcao"/> as da 2ª, que tem a própria distribuição de vagas — nulas quando
/// a inscrição não tem 2ª opção. Os documentos valem para as duas opções.
/// </summary>
public sealed record AvaliacaoDaInscricaoDto(
    ModalidadesDaInscricaoDto Modalidades, DocumentosDaInscricaoDto Documentos, ModalidadesDaInscricaoDto? ModalidadesSegundaOpcao = null)
{
    /// <param name="fases">As fases que a resposta lista, na ordem do cronograma.</param>
    public static AvaliacaoDaInscricaoDto De(
        ResultadoDaAvaliacaoDaInscricao resultado,
        IEnumerable<FaseCronograma> fases,
        IReadOnlyList<ArquivoDaApresentacaoDto> arquivos,
        ContextoDaVersaoFixada contexto, IEnderecoNoAcervoPublico endereco, IPermissaoParaAlterarArquivos permissao)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(arquivos);

        return new AvaliacaoDaInscricaoDto(
            ProjetarModalidades(resultado.Modalidades),
            ProjetarDocumentos(resultado.Documentos, fases, arquivos, contexto, endereco, permissao),
            resultado.ModalidadesSegundaOpcao is { } daSegunda ? ProjetarModalidades(daSegunda) : null);
    }

    private static DocumentosDaInscricaoDto ProjetarDocumentos(
        DocumentosDaInscricao documentos, IEnumerable<FaseCronograma> fases,
        IReadOnlyList<ArquivoDaApresentacaoDto> arquivos, ContextoDaVersaoFixada contexto, IEnderecoNoAcervoPublico endereco, IPermissaoParaAlterarArquivos permissao)
    {
        ILookup<Guid, DocumentoAvaliado> porFase = documentos.Itens
            .Where(static d => d.Situacao != SituacaoDoDocumento.NaoExigido)
            .ToLookup(static d => d.Documento.ExigidoNaFaseId);
        return new DocumentosDaInscricaoDto(
            [.. fases.OrderBy(static f => f.Ordem).Select(f => new FaseDosDocumentosDto(
                f.Id, f.Codigo, f.Ordem,
                [.. porFase[f.Id].Select(d => Documento(d, f, arquivos, contexto, endereco, permissao))],
                [.. documentos.PendenciasPorFase.GetValueOrDefault(f.Id, []).Select(Pendencia)]))]);
    }

    private static ModalidadesDaInscricaoDto ProjetarModalidades(ModalidadesDeConcorrencia modalidades) =>
        new(
            modalidades.Derivada,
            modalidades.Situacao is { } situacao ? CodigoComRotulo<SituacaoDasModalidades>.De(situacao) : null,
            [.. modalidades.Itens.Select(static m => new ModalidadeDaInscricaoDto(m.Codigo, m.Nome, m.Ordem))],
            [.. modalidades.Pendencias.Select(Pendencia)]);

    private static PendenciaDaAvaliacaoDto Pendencia(PendenciaDaAvaliacao pendencia) =>
        new(pendencia.DadoCodigo, pendencia.Rotulo, pendencia.SecaoCodigo);

    private static DocumentoDaInscricaoDto Documento(DocumentoAvaliado avaliado, FaseCronograma fase, IReadOnlyList<ArquivoDaApresentacaoDto> arquivos, ContextoDaVersaoFixada contexto, IEnderecoNoAcervoPublico endereco, IPermissaoParaAlterarArquivos permissao)
    {
        DocumentoExigido documento = avaliado.Documento;
        return new DocumentoDaInscricaoDto(
            documento.Id, documento.TipoDocumentoCodigo, documento.TipoDocumentoNome, documento.Obrigatorio,
            documento.FormularioCodigo?.Valor,
            documento.ExigidoNaEtapaId, Formatos(avaliado.QueRecebeOArquivo), ModeloDocumental(contexto.ModelosDasExigencias?.GetValueOrDefault(documento.Id), endereco),
            CodigoComRotulo<SituacaoDoDocumento>.De(avaliado.Situacao), avaliado.GrupoCodigo, avaliado.OcorrenciaId,
            [.. avaliado.Grupos.Select(static g => new GrupoDeComprovacaoDto(g.GrupoId, CodigoComRotulo<FormaDeComprovacao>.De(g.Forma), g.Minimo, g.GrupoDoFormularioParaRepeticao))],
            avaliado.GrupoDoFormularioParaRepeticao,
            [.. ArquivoDaApresentacao.FormatosAceitosPor(avaliado.QueRecebeOArquivo).Select(CodigoComRotulo<FormatoPermitido>.De)],
            ArquivoDaApresentacao.LimiteAnunciadoDe(avaliado.QueRecebeOArquivo), avaliado.QuantidadeMinima,
            [.. arquivos.Where(a => a.ExigenciaId == documento.Id && a.OcorrenciaId == avaliado.OcorrenciaId)], AcoesDoDocumento(avaliado, fase, contexto, permissao))
        { ExigenciaDeEnvioId = avaliado.ExigenciaDeEnvio?.Id, DispensadoPeloGrupo = avaliado.DispensadoPeloGrupo && !avaliado.DispensaAguardaPessoas };
    }

    private static AcoesDoDocumentoDto AcoesDoDocumento(DocumentoAvaliado avaliado, FaseCronograma fase, ContextoDaVersaoFixada contexto, IPermissaoParaAlterarArquivos permissao)
    {
        DocumentoExigido documento = avaliado.Documento;
        string formulario = (documento.FormularioCodigo ?? throw new InvalidOperationException("A exigência não tem formulário.")).Valor;
        string? grupoRepetido = ExigenciaDaInscricao.Localizar(contexto.Configuracao.RegrasDeComprovacao, documento.Id)?.GrupoRepetido;
        return new(avaliado.ExigenciaDeEnvio is null
            && permissao.RecebeArquivoNaFase(documento, grupoRepetido, fase, contexto)
            && permissao.RecusaDaOcorrencia(formulario, grupoRepetido, avaliado.OcorrenciaId) is null
            && permissao.RecusaDaAlteracao(formulario) is null);
    }

    private static ModeloDocumentalCertameDto? ModeloDocumental(ModeloDaExigencia? modelo, IEnderecoNoAcervoPublico endereco) =>
        modelo is null ? null : new(modelo.Nome,
            [.. modelo.Arquivos.Select(a => new ArquivoDoModeloCertameDto(CodigoComRotulo<Unifesspa.UniPlus.Kernel.Domain.Enums.FormatoDoArquivoDoModelo>.De(a.Formato), a.TamanhoBytes, endereco.De(a.ChaveNoAcervo)))]);

    private static FormatosAceitosCertameDto Formatos(DocumentoExigido documento) =>
        new(documento.FormatosPermitidos.Qualquer, documento.FormatosPermitidos.Lista?.Select(static e => CodigoComRotulo<FormatoPermitido>.De(e.Formato)).ToList());


}

/// <summary>
/// Os documentos que o edital exige do candidato, diante das respostas dele (UNI-REQ-0069, UNI-REQ-0077),
/// pelas fases do cronograma.
/// </summary>
public sealed record DocumentosDaInscricaoDto(IReadOnlyList<FaseDosDocumentosDto> Fases);

/// <summary>
/// Uma fase do cronograma, as exigências dela que se aplicam ou podem se aplicar ao candidato, e o que
/// falta responder para saber se as que podem ser exigidas nela se aplicam.
/// </summary>
public sealed record FaseDosDocumentosDto(
    Guid FaseId,
    string Codigo,
    int Ordem,
    IReadOnlyList<DocumentoDaInscricaoDto> Documentos,
    IReadOnlyList<PendenciaDaAvaliacaoDto> Pendencias);

/// <summary>
/// Uma exigência documental diante do candidato.
/// </summary>
/// <param name="ExigenciaId">A exigência na versão fixada, que identifica a vaga do documento.</param>
/// <param name="FormularioCodigo">O código do formulário em que o documento é apresentado; nulo quando a exigência não o declara.</param>
/// <param name="EtapaId">A etapa da fase em que o documento é exigido; nula quando vale a fase inteira.</param>
/// <param name="Situacao">
/// <c>PENDENTE</c> — se aplica e falta enviar —, <c>SATISFEITA</c> — se aplica e os documentos enviados a atendem —,
/// <c>PODE_SER_EXIGIDO</c> — falta um dado para saber se é exigido — ou
/// <c>DEPENDE_DE_FASE_POSTERIOR</c> — decide um dado que só se conhece depois da inscrição.
/// </param>
/// <param name="GrupoCodigo">O grupo de membros a que a exigência se liga, uma vez por membro; nulo fora de repetição.</param>
/// <param name="OcorrenciaId">A ocorrência do grupo a que a exigência se liga; nula quando ainda não se sabe quais membros o grupo tem.</param>
/// <param name="FormatosAceitos">Os formatos que a exigência aceita (PDF, JPEG, PNG); "qualquer" são os três.</param>
/// <param name="TamanhoMaximoBytes">O menor limite efetivo entre os formatos aceitos; o servidor confere o do formato escolhido.</param>
/// <param name="QuantidadeMinima">Quantas apresentações a exigência pede; uma apresentação com frente e verso conta uma.</param>
/// <param name="Arquivos">Os arquivos confirmados desta exigência e ocorrência.</param>
/// <param name="Grupos">
/// Os grupos de comprovação que contêm a exigência, do mais externo ao mais interno. A repetição
/// por membro vale para cada item do grupo que a declara.
/// </param>
/// <param name="GrupoDoFormularioParaRepeticao">
/// O grupo de membros pelo qual a própria exigência se repete, quando a repetição começa nela; nulo
/// quando ela não se repete ou quando a repetição vem de um grupo que a contém.
/// </param>
public sealed record DocumentoDaInscricaoDto(
    Guid ExigenciaId,
    string TipoDocumentoCodigo,
    string Nome,
    bool Obrigatorio,
    string? FormularioCodigo,
    Guid? EtapaId,
    FormatosAceitosCertameDto Formatos,
    ModeloDocumentalCertameDto? Modelo,
    CodigoComRotulo<SituacaoDoDocumento> Situacao,
    string? GrupoCodigo,
    string? OcorrenciaId,
    IReadOnlyList<GrupoDeComprovacaoDto> Grupos,
    string? GrupoDoFormularioParaRepeticao,
    IReadOnlyList<CodigoComRotulo<FormatoPermitido>> FormatosAceitos,
    long TamanhoMaximoBytes,
    int QuantidadeMinima,
    IReadOnlyList<ArquivoDaApresentacaoDto> Arquivos,
    AcoesDoDocumentoDto Acoes)
{
    /// <summary>
    /// A exigência cujo arquivo esta usa; nulo quando ela recebe o próprio arquivo. O arquivo se envia e se remove só lá, e os
    /// formatos e o tamanho máximo anunciados aqui são os dela (UNI-REQ-0665).
    /// </summary>
    public Guid? ExigenciaDeEnvioId { get; init; }

    [Description("Verdadeiro quando o conjunto de que o documento faz parte já foi atendido por outro documento verificado. O documento ainda pode ser enviado.")]
    public required bool DispensadoPeloGrupo { get; init; }
}

public sealed record AcoesDoDocumentoDto(bool PodeEnviarArquivo);

/// <summary>
/// Um grupo que exige todos os itens ou uma quantidade mínima deles, com repetição por membro quando declarada.
/// </summary>
public sealed record GrupoDeComprovacaoDto(Guid GrupoId, CodigoComRotulo<FormaDeComprovacao> Forma, int? Minimo, string? GrupoDoFormularioParaRepeticao);

/// <summary>
/// As modalidades em que o candidato concorre (UNI-REQ-0076). Sem derivação da modalidade na versão,
/// <see cref="Derivada"/> é falso e <see cref="Situacao"/> é nula. A situação é <c>CONCORRE</c>,
/// <c>NAO_CONCORRE</c> ou <c>FALTA_RESPONDER</c>; nesta, <see cref="Pendencias"/> diz o que falta.
/// </summary>
public sealed record ModalidadesDaInscricaoDto(
    bool Derivada,
    CodigoComRotulo<SituacaoDasModalidades>? Situacao,
    IReadOnlyList<ModalidadeDaInscricaoDto> Itens,
    IReadOnlyList<PendenciaDaAvaliacaoDto> Pendencias);

/// <summary>Uma modalidade em que o candidato concorre, com o nome congelado na publicação e a ordem das ofertadas.</summary>
public sealed record ModalidadeDaInscricaoDto(string Codigo, string Nome, int Ordem);

/// <summary>Um campo ou grupo que falta responder, com o rótulo e a seção do formulário em que está.</summary>
public sealed record PendenciaDaAvaliacaoDto(string DadoCodigo, string Rotulo, string? SecaoCodigo);
