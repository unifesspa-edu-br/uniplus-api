namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

using Errors;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;

using ValueObjects;

/// <summary>
/// Recusa o envio em que não dá para saber se um documento é exigido porque falta um dado, e com isso um obrigatório
/// deixaria de ser pedido. Essas exigências não contam entre os documentos ausentes (UNI-REQ-0028).
/// </summary>
public static class ExigenciasSemDecisao
{
    /// <summary>
    /// Fora de grupo de quantidade mínima, uma recusa por documento obrigatório e pessoa. No grupo, uma só, quando algum
    /// documento dele, obrigatório ou não, espera um dado e algum obrigatório ainda não foi atendido. Não se recusa pelo que
    /// depende de fase posterior nem pelo que espera um dado já explicado por outra causa. A verificação do vínculo que falta é
    /// uma recusa à parte, por último: o documento que só espera por ela não ganha a recusa própria.
    /// </summary>
    /// <param name="outrasRecusas">
    /// As recusas já apuradas no envio: não se recusa de novo o campo já recusado nem o grupo com documento já apontado.
    /// </param>
    public static IReadOnlyList<FieldError> Recusas(
        ConfiguracaoAvaliavel configuracao, ResultadoDaAvaliacaoDaInscricao avaliacao,
        IReadOnlyCollection<FieldError> outrasRecusas)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(outrasRecusas);
        EsperaPeloVinculoAtivo vinculo = new(avaliacao.Formulario);
        OutrasCausas causas = new(configuracao, vinculo,
            outrasRecusas.Select(static r => r.Field).OfType<string>().ToHashSet(StringComparer.Ordinal));
        HashSet<Guid> foraDaContagem = ExigenciasForaDaContagem(configuracao);
        IReadOnlyList<DocumentosAConferir> aConferir = AConferir(avaliacao);
        IEnumerable<FieldError> semDecisao = aConferir.Select(d => RecusaDe(d, causas, foraDaContagem)).OfType<FieldError>();
        return aConferir.Any(d => vinculo.Impede(d.Documentos, d.SaoDeGrupo, foraDaContagem))
            ? [.. semDecisao, EsperaPeloVinculoAtivo.Recusa]
            : [.. semDecisao];
    }

    private static List<DocumentosAConferir> AConferir(ResultadoDaAvaliacaoDaInscricao avaliacao) =>
        [.. avaliacao.Documentos.DosFormulariosAvaliados
            .Where(static d => !d.DispensadoPeloGrupo)
            .GroupBy(ChaveDaRecusa)
            .Select(static g => new DocumentosAConferir([.. g], g.Key.OcorrenciaId, g.Key.EhGrupo))];

    private static FieldError? RecusaDe(DocumentosAConferir aConferir, OutrasCausas causas, HashSet<Guid> foraDaContagem) =>
        aConferir.SaoDeGrupo
            ? RecusaDoGrupo(aConferir.Documentos, aConferir.OcorrenciaId, causas, foraDaContagem)
            : RecusaDoDocumento(aConferir.Documentos[0], causas);

    // Como na lista de ausentes, não se pede o documento cujas apresentações a contagem não confere.
    private static HashSet<Guid> ExigenciasForaDaContagem(ConfiguracaoAvaliavel configuracao) =>
        [.. configuracao.RegrasAvaliadas.RegrasSemGrupo
            .SelectMany(static r => r.EnumerarRegraEItens())
            .Where(static r => r.Distincao is { ConferivelPelaContagem: false })
            .Select(static r => r.DocumentoExigidoId!.Value)];

    // O grupo de quantidade mínima mais externo se confere de uma vez; uma vez por pessoa quando ele se repete por pessoa.
    private static (Guid ExigenciaOuGrupo, string? OcorrenciaId, bool EhGrupo) ChaveDaRecusa(DocumentoAvaliado documento)
    {
        GrupoDeComprovacao[] externos = [.. documento.Grupos.TakeWhile(static g => g.Forma != FormaDeComprovacao.QuantidadeMinimaDeItens)];
        if (externos.Length == documento.Grupos.Count)
        {
            return (documento.Documento.Id, documento.OcorrenciaId, false);
        }

        GrupoDeComprovacao deQuantidade = documento.Grupos[externos.Length];
        bool repetePorPessoa = externos.Append(deQuantidade).Any(static g => g.GrupoDoFormularioParaRepeticao is not null);
        return (deQuantidade.GrupoId, repetePorPessoa ? documento.OcorrenciaId : null, true);
    }

    private static FieldError? RecusaDoDocumento(DocumentoAvaliado documento, OutrasCausas causas) =>
        GrupoQueAguardaDado.EhObrigatorioSemDecisao(documento) && !causas.Explicam(documento)
            ? Recusa(documento.Documento.Id, documento.OcorrenciaId, MensagemDeSemDecisao([documento]))
            : null;

    private static FieldError? RecusaDoGrupo(
        DocumentoAvaliado[] grupo, string? ocorrenciaId, OutrasCausas causas, HashSet<Guid> foraDaContagem)
    {
        if (causas.ApontamPara(grupo, ocorrenciaId))
        {
            return null;
        }

        DocumentoAvaliado[] semDecisao = [.. grupo.Where(d => d.Situacao == SituacaoDoDocumento.PodeSerExigido && !causas.Explicam(d))];
        return GrupoQueAguardaDado.Decidir(grupo, semDecisao, foraDaContagem) is { } impedimento
            ? RecusaDoImpedimento(impedimento, ocorrenciaId)
            : null;
    }

    private static FieldError RecusaDoImpedimento(ImpedimentoDoGrupo impedimento, string? ocorrenciaId) =>
        impedimento.ObrigatoriosSemAnexo is [var primeiro, ..]
            ? Recusa(primeiro.QueRecebeOArquivo.Id, ocorrenciaId,
                $"Falta documento neste grupo. Anexe {EntreAspas(impedimento.ObrigatoriosSemAnexo)} e aguarde a verificação, ou informe o dado que decide se {EntreAspas(impedimento.SemDecisao)} é exigido.")
            : RecusaDoSemDecisao(impedimento.SemDecisao, ocorrenciaId);

    // Cita o obrigatório que espera o dado; só quando outra causa já explica todos eles, os facultativos.
    private static FieldError RecusaDoSemDecisao(IReadOnlyList<DocumentoAvaliado> semDecisao, string? ocorrenciaId)
    {
        DocumentoAvaliado[] obrigatorios = [.. semDecisao.Where(GrupoQueAguardaDado.EhObrigatorioSemDecisao)];
        IReadOnlyList<DocumentoAvaliado> citados = obrigatorios.Length > 0 ? obrigatorios : semDecisao;
        return Recusa(citados[0].Documento.Id, ocorrenciaId, MensagemDeSemDecisao(citados));
    }

    private static string[] Nomes(IReadOnlyList<DocumentoAvaliado> documentos) =>
        [.. documentos.Select(static d => d.Documento.TipoDocumentoNome).Distinct(StringComparer.Ordinal)];

    private static string EntreAspas(IReadOnlyList<DocumentoAvaliado> documentos) => $"'{string.Join("' ou '", Nomes(documentos))}'";

    private static string MensagemDeSemDecisao(IReadOnlyList<DocumentoAvaliado> documentos) => Nomes(documentos) is [var unico]
        ? $"Não é possível saber se o documento '{unico}' é exigido, porque falta um dado."
        : $"Não é possível saber quais destes documentos são exigidos, porque falta um dado: {string.Join(" ou ", Nomes(documentos))}.";

    private static FieldError Recusa(Guid exigenciaId, string? ocorrenciaId, string mensagem) => new(
        DocumentosDaInscricao.CampoDoDocumento(exigenciaId, ocorrenciaId),
        new DomainError(PreenchimentoDaConvocacaoErrorCodes.ExigenciaSemDecisao, mensagem));

    // Os documentos que têm uma recusa só: um documento e pessoa, ou os de um grupo de quantidade mínima.
    private sealed record DocumentosAConferir(DocumentoAvaliado[] Documentos, string? OcorrenciaId, bool SaoDeGrupo);

    // Outra explicação para o que falta: um campo ou um documento já recusado, ou o vínculo que ainda não foi verificado.
    private sealed class OutrasCausas(
        ConfiguracaoAvaliavel configuracao, EsperaPeloVinculoAtivo vinculo, IReadOnlySet<string> camposRecusados)
    {
        // A falta de quem usa o arquivo de outra é apontada na que o recebe, e por isso as duas contam.
        internal bool ApontamPara(DocumentoAvaliado[] grupo, string? ocorrenciaDoGrupo) => grupo.Any(d =>
            Aponta(d.Documento.Id, d, ocorrenciaDoGrupo) || Aponta(d.QueRecebeOArquivo.Id, d, ocorrenciaDoGrupo));

        private bool Aponta(Guid exigenciaId, DocumentoAvaliado documento, string? ocorrenciaDoGrupo) =>
            camposRecusados.Contains(DocumentosDaInscricao.CampoDoDocumento(exigenciaId, documento.OcorrenciaId))
            || camposRecusados.Contains(DocumentosDaInscricao.CampoDoDocumento(exigenciaId, ocorrenciaDoGrupo));

        internal bool Explicam(DocumentoAvaliado documento)
        {
            DependenciasDaInscricao.CitacoesDosGatilhos citacoes = new ColetorDeCitacoes(configuracao.Definicao, id => id == documento.Documento.Id)
                .Coletar(configuracao.RegrasAvaliadas.RegrasSemGrupo);
            return vinculo.EhOUnicoDadoQueFalta(documento) || EsperaCampoRecusado(documento, citacoes);
        }

        private bool EsperaCampoRecusado(DocumentoAvaliado documento, DependenciasDaInscricao.CitacoesDosGatilhos citacoes)
        {
            DependenciasDaAvaliacao dependencias = DependenciasDaInscricao.DependenciasDe(configuracao, citacoes);
            HashSet<string> esperados = new([.. dependencias.Dados, .. dependencias.Grupos, .. DadosDaPessoa(documento)], StringComparer.Ordinal);
            return camposRecusados.Any(campo => esperados.Contains(SemAPessoa(campo, documento.OcorrenciaId)));
        }

        // A idade de um membro é calculada da data de nascimento dele, que é o campo que a recusa cita.
        private static IEnumerable<string> DadosDaPessoa(DocumentoAvaliado documento) => documento.GrupoCodigo is { } grupo
            ? documento.Documento.Condicoes.SelectMany(static c => DerivadosDoSistema.DependenciasDoMembro(c.Dado)).Select(dado => $"{grupo}.{dado}")
            : [];

        // A recusa do campo de um grupo vem como GRUPO.pessoa.CAMPO, e a dependência é GRUPO.CAMPO.
        private static string SemAPessoa(string campo, string? ocorrenciaId) =>
            campo.Split('.') is [var grupo, var pessoa, var dado] && (ocorrenciaId is null || ocorrenciaId == pessoa)
                ? $"{grupo}.{dado}"
                : campo;

    }
}
