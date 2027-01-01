namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;

using ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using ValueObjects;

/// <summary>Apura os documentos obrigatórios da inscrição ainda não comprovados, inclusive por ocorrência (UNI-REQ-0028).</summary>
public static class DocumentosAusentesDaInscricao
{
    /// <param name="formulariosAvaliados">Os códigos dos formulários avaliados: só as exigências ligadas a eles contam como ausentes.</param>
    public static IReadOnlyList<DocumentoAusente> Apurar(
        RegrasDeComprovacaoDaVersao regras, ResultadoDaComprovacao resultado, IReadOnlyCollection<CodigoDoFormulario> formulariosAvaliados)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(formulariosAvaliados);
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia = resultado.SituacoesDeRegraPorOcorrencia
            .ToDictionary(static e => (e.RegraDeComprovacaoId, e.OcorrenciaId), static e => e.Situacao);
        List<DocumentoAusente> ausentes = [];
        foreach (RegraDeComprovacao regraSemGrupo in regras.RegrasSemGrupo)
        {
            Percorrer(regraSemGrupo, null, resultado, porOcorrencia, ausentes);
        }
        return NaExigenciaQueRecebe(SomenteDosFormularios(ausentes, formulariosAvaliados), regras.Exigencias());
    }

    // A falta se aponta onde o arquivo entra, e duas finalidades do mesmo arquivo dão uma falta só.
    private static List<DocumentoAusente> NaExigenciaQueRecebe(List<DocumentoAusente> ausentes, IReadOnlyList<DocumentoExigido> exigencias) =>
        SemAsJaCobertas([.. ausentes
            .Select(ausente => ausente with { Alternativas = [.. ausente.Alternativas.Select(d => EnvioDasExigencias.QueRecebeOArquivoDe(exigencias, d)).DistinctBy(static d => d.Id)] })
            .DistinctBy(static ausente => (string.Join('|', ausente.Alternativas.Select(static d => d.Id)), ausente.OcorrenciaId))]);

    // Quem anexa o documento cobrado sozinho também atende a escolha de um só que o oferece: ela não se cobra à parte.
    private static List<DocumentoAusente> SemAsJaCobertas(List<DocumentoAusente> ausentes)
    {
        HashSet<(Guid, string?)> cobradosSozinhos =
            [.. ausentes.Where(static a => a.Alternativas.Count == 1).Select(static a => (a.Alternativas[0].Id, a.OcorrenciaId))];
        return [.. ausentes.Where(a => a.Alternativas.Count == 1 || !a.UmaBasta
            || !a.Alternativas.Any(d => cobradosSozinhos.Contains((d.Id, a.OcorrenciaId))))];
    }

    private static List<DocumentoAusente> SomenteDosFormularios(List<DocumentoAusente> ausentes, IReadOnlyCollection<CodigoDoFormulario> formularios) =>
        [.. ausentes
            .Select(ausente => ausente with { Alternativas = [.. ausente.Alternativas.Where(d => formularios.Contains(d.FormularioCodigo))] })
            .Where(static ausente => ausente.Alternativas.Count > 0)];

    private static void Percorrer(RegraDeComprovacao regra, string? ocorrenciaId, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia, List<DocumentoAusente> ausentes)
    {
        if (regra.GrupoDoFormularioParaRepeticao is not null && ocorrenciaId is null)
        {
            foreach (string ocorrencia in porOcorrencia.Keys.Where(k => k.RegraId == regra.Id).Select(static k => k.OcorrenciaId).Order(StringComparer.Ordinal))
            {
                Percorrer(regra, ocorrencia, resultado, porOcorrencia, ausentes);
            }
            return;
        }
        PercorrerNoEscopo(regra, ocorrenciaId, resultado, porOcorrencia, ausentes);
    }

    private static void PercorrerNoEscopo(RegraDeComprovacao regra, string? ocorrenciaId, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia, List<DocumentoAusente> ausentes)
    {
        if (regra.Forma == FormaDeComprovacao.TodosOsItens)
        {
            PercorrerItensObrigatorios(regra, ocorrenciaId, resultado, porOcorrencia, ausentes);
            return;
        }
        if (SituacaoDe(regra, ocorrenciaId, resultado, porOcorrencia) == SituacaoDaComprovacao.PendenteDeComprovacao)
        {
            RegistrarAusentes(regra, ocorrenciaId, resultado, porOcorrencia, ausentes);
        }
    }

    private static void PercorrerItensObrigatorios(RegraDeComprovacao regra, string? ocorrenciaId, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia, List<DocumentoAusente> ausentes)
    {
        if (SituacaoDe(regra, ocorrenciaId, resultado, porOcorrencia) is not (SituacaoDaComprovacao.PendenteDeComprovacao or SituacaoDaComprovacao.SemPossibilidadeDeCumprimento))
        {
            return;
        }
        foreach (RegraDeComprovacao item in regra.Itens)
        {
            Percorrer(item, ocorrenciaId, resultado, porOcorrencia, ausentes);
        }
    }

    private static void RegistrarAusentes(RegraDeComprovacao regra, string? ocorrenciaId, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia, List<DocumentoAusente> ausentes)
    {
        List<DocumentoAusente> faltasPorPessoa = FaltasPorPessoa(regra, ocorrenciaId, resultado, porOcorrencia);
        if (faltasPorPessoa.Count == 0)
        {
            RegistrarFaltaDaRegra(regra, ocorrenciaId, resultado, porOcorrencia, ausentes);
            return;
        }

        RegistrarDocumentosComuns(regra, resultado, porOcorrencia, ausentes);
        ausentes.AddRange(faltasPorPessoa);
    }

    private static void RegistrarFaltaDaRegra(RegraDeComprovacao regra, string? ocorrenciaId, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia, List<DocumentoAusente> ausentes)
    {
        DocumentoExigido[] faltantes = [.. Pendentes(regra.EnumerarRegraEItens(), ocorrenciaId, resultado, porOcorrencia)
            .Where(static d => d.Obrigatorio)];
        if (faltantes.Length == 0)
        {
            return;
        }

        DocumentoExigido[] citados = AindaNecessarios(faltantes, regra, ocorrenciaId, resultado, porOcorrencia);
        ausentes.Add(new DocumentoAusente(citados, ocorrenciaId) { UmaBasta = UmDocumentoAtende(regra) });
    }

    // O item que se pede a cada pessoa do grupo do formulário: uma falta por pessoa a quem falta o documento.
    private static List<DocumentoAusente> FaltasPorPessoa(RegraDeComprovacao regra, string? ocorrenciaId,
        ResultadoDaComprovacao resultado, Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia)
    {
        if (ocorrenciaId is not null || regra.QuantidadeMinima <= 1)
        {
            return [];
        }
        List<DocumentoAusente> faltas = [];
        foreach (RegraDeComprovacao itemPorPessoa in ForaDeGrupoAtendido(regra, null, resultado, porOcorrencia)
            .Where(static item => item.GrupoDoFormularioParaRepeticao is not null))
        {
            Percorrer(itemPorPessoa, null, resultado, porOcorrencia, faltas);
        }
        return faltas;
    }

    // Os documentos comuns do conjunto que ainda faltam, citados uma vez só, antes das faltas por pessoa.
    private static void RegistrarDocumentosComuns(RegraDeComprovacao regra, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia, List<DocumentoAusente> ausentes)
    {
        DocumentoExigido[] comuns = [.. Pendentes(
            ForaDeGrupoAtendido(regra, null, resultado, porOcorrencia).Where(static r => r.GrupoDoFormularioParaRepeticao is null),
            null, resultado, porOcorrencia).Where(static d => d.Obrigatorio)];
        if (comuns.Length == 0)
        {
            return;
        }
        ausentes.Add(new DocumentoAusente(comuns, null) { UmaBasta = UmDocumentoAtende(regra) });
    }

    // O que um grupo interno já atendido dispensa não se cita. Se só ele tinha o obrigatório, a recusa continua, sobre os
    // documentos que ainda servem.
    private static DocumentoExigido[] AindaNecessarios(DocumentoExigido[] faltantes, RegraDeComprovacao regra, string? ocorrenciaId,
        ResultadoDaComprovacao resultado, Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia)
    {
        DocumentoExigido[] pendentes = [.. Pendentes(
            ForaDeGrupoAtendido(regra, ocorrenciaId, resultado, porOcorrencia), ocorrenciaId, resultado, porOcorrencia)];
        DocumentoExigido[] obrigatorios = [.. pendentes.Where(static d => d.Obrigatorio)];
        return obrigatorios.Length > 0 ? obrigatorios : pendentes.Length > 0 ? pendentes : faltantes;
    }

    private static IEnumerable<DocumentoExigido> Pendentes(IEnumerable<RegraDeComprovacao> regras, string? ocorrenciaId,
        ResultadoDaComprovacao resultado, Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia) => regras
        .Where(static n => n.Forma == FormaDeComprovacao.Documento && (n.Distincao is null || n.Distincao.ConferivelPelaContagem))
        .Where(n => SituacaoDe(n, ocorrenciaId, resultado, porOcorrencia) == SituacaoDaComprovacao.PendenteDeComprovacao)
        .Select(static n => n.DocumentoExigido!);

    // Sem pessoa informada, a regra que se repete volta inteira: os itens dela só têm situação por pessoa.
    private static IEnumerable<RegraDeComprovacao> ForaDeGrupoAtendido(RegraDeComprovacao regra, string? ocorrenciaId,
        ResultadoDaComprovacao resultado, Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia) =>
        regra.Forma == FormaDeComprovacao.Documento || (ocorrenciaId is null && regra.GrupoDoFormularioParaRepeticao is not null)
            ? [regra]
            : regra.Itens
                .Where(item => item.Forma != FormaDeComprovacao.QuantidadeMinimaDeItens
                    || SituacaoDe(item, ocorrenciaId, resultado, porOcorrencia) != SituacaoDaComprovacao.Cumprida)
                .SelectMany(item => ForaDeGrupoAtendido(item, ocorrenciaId, resultado, porOcorrencia));

    private static bool UmDocumentoAtende(RegraDeComprovacao regra) =>
        regra.QuantidadeMinima == 1 && regra.Itens.All(static i => i.Forma == FormaDeComprovacao.Documento);

    private static SituacaoDaComprovacao SituacaoDe(RegraDeComprovacao regra, string? ocorrenciaId, ResultadoDaComprovacao resultado,
        Dictionary<(Guid RegraId, string OcorrenciaId), SituacaoDaComprovacao> porOcorrencia) => ocorrenciaId is null
        ? resultado.SituacoesPorRegra.GetValueOrDefault(regra.Id, SituacaoDaComprovacao.AguardandoDados)
        : porOcorrencia.GetValueOrDefault((regra.Id, ocorrenciaId), SituacaoDaComprovacao.AguardandoDados);
}
