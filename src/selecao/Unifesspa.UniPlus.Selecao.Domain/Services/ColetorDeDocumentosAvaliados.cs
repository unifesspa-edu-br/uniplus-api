namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;

using ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

using ValueObjects;

internal sealed class ColetorDeDocumentosAvaliados(
    ResultadoDaComprovacao resultado, IReadOnlyDictionary<string, AvaliacaoGrupo> grupos, ExigenciasQueAguardamDados deFasePosterior)
{
    private readonly List<DocumentoAvaliado> _documentos = [];
    private readonly Dictionary<Guid, RegraDeComprovacao> _conjuntos = [];

    internal List<DocumentoAvaliado> Coletar(RegrasDeComprovacaoDaVersao regras)
    {
        foreach (RegraDeComprovacao regraSemGrupo in regras.RegrasSemGrupo)
        {
            ColetarRegra(regraSemGrupo, [], null);
        }

        IReadOnlyList<DocumentoExigido> exigencias = regras.Exigencias();
        return [.. _documentos.Select(avaliado => ComOEnvio(avaliado, exigencias))];
    }

    private static DocumentoAvaliado ComOEnvio(DocumentoAvaliado avaliado, IReadOnlyList<DocumentoExigido> exigencias)
    {
        DocumentoExigido recebe = EnvioDasExigencias.QueRecebeOArquivoDe(exigencias, avaliado.Documento);
        return recebe.Id == avaliado.Documento.Id ? avaliado : avaliado with { ExigenciaDeEnvio = recebe };
    }

    private bool GrupoAtendido(Guid grupoId, string? ocorrenciaId) =>
        (ocorrenciaId is not null
            && resultado.SituacoesDeRegraPorOcorrencia.FirstOrDefault(e => e.RegraDeComprovacaoId == grupoId && e.OcorrenciaId == ocorrenciaId) is { } daOcorrencia
                ? daOcorrencia.Situacao
                : resultado.SituacoesPorRegra.GetValueOrDefault(grupoId, SituacaoDaComprovacao.AguardandoDados)) == SituacaoDaComprovacao.Cumprida;

    private void ColetarRegra(RegraDeComprovacao regra, IReadOnlyList<GrupoDeComprovacao> ancestrais, string? grupoRepetido)
    {
        string? repetido = regra.GrupoDoFormularioParaRepeticao ?? grupoRepetido;
        if (regra.Forma == FormaDeComprovacao.Documento)
        {
            ColetarDocumento(regra, ancestrais, repetido);
            return;
        }

        _conjuntos[regra.Id] = regra;
        IReadOnlyList<GrupoDeComprovacao> dosItens = GruposDosItens(regra, ancestrais);
        foreach (RegraDeComprovacao item in regra.Itens)
        {
            ColetarRegra(item, dosItens, repetido);
        }
    }

    private static IReadOnlyList<GrupoDeComprovacao> GruposDosItens(RegraDeComprovacao regra, IReadOnlyList<GrupoDeComprovacao> ancestrais) =>
    [
        .. ancestrais,
        new GrupoDeComprovacao(regra.Id, regra.Forma, regra.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens ? regra.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao : null,
            regra.GrupoDoFormularioParaRepeticao, regra.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens ? regra.ConsequenciaDoDescumprimento?.Codigo() : null),
    ];

    private DocumentoAvaliado Avaliado(RegraDeComprovacao regra, IReadOnlyList<GrupoDeComprovacao> ancestrais, string? repetido,
        StatusResolucaoExigencia status, string? ocorrenciaId)
    {
        DocumentoExigido documento = regra.DocumentoExigido!;
        SituacaoDoDocumento situacao = DocumentosAvaliadosDaInscricao.Situacao(status, deFasePosterior.Aguarda(documento.Id, ocorrenciaId));
        GrupoDeComprovacao[] atendidos = situacao == SituacaoDoDocumento.Satisfeita ? [] :
        [
            .. ancestrais.Where(g => g.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens && GrupoAtendido(g.GrupoId, ocorrenciaId)),
        ];
        return new(documento, situacao, repetido, ocorrenciaId, ancestrais, regra.GrupoDoFormularioParaRepeticao,
            regra.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao,
            DispensadoPeloGrupo: atendidos.Length > 0)
        {
            DispensaAguardaPessoas = atendidos.Length > 0 && !atendidos.Any(g => ValeSemSaberDasPessoas(g, ancestrais)),
        };
    }

    // O conjunto avaliado por pessoa já está atendido para aquela pessoa, quaisquer que sejam as outras.
    private bool ValeSemSaberDasPessoas(GrupoDeComprovacao grupo, IReadOnlyList<GrupoDeComprovacao> ancestrais) =>
        ancestrais.TakeWhile(a => a.GrupoId != grupo.GrupoId).Append(grupo).Any(static a => a.GrupoDoFormularioParaRepeticao is not null)
        || NaoDependeDePessoas(_conjuntos[grupo.GrupoId]);

    // O grupo de pessoas sem ocorrências vale como não exigido; enquanto a lista não é conhecida, isso ainda pode mudar.
    private bool NaoDependeDePessoas(RegraDeComprovacao regra)
    {
        if (regra.GrupoDoFormularioParaRepeticao is { } grupo)
        {
            return !PessoasPorInformar(grupos.GetValueOrDefault(grupo));
        }

        if (regra.Forma == FormaDeComprovacao.Documento)
        {
            return true;
        }

        return regra.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens && GrupoAtendido(regra.Id, null)
            ? regra.Itens.Count(item => GrupoAtendido(item.Id, null) && NaoDependeDePessoas(item))
                >= (regra.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao)
            : regra.Itens.All(NaoDependeDePessoas);
    }

    private static bool PessoasPorInformar(AvaliacaoGrupo? grupo) => grupo?.Visivel switch
    {
        Ternario.Indeterminado => true,
        Ternario.Verdadeiro => !grupo.ContagemValida || !grupo.OcorrenciaDoCandidatoValida
            || (grupo.Ocorrencias.Count == 0 && grupo.Estado == EstadoDado.Indeterminado),
        _ => false,
    };

    private void ColetarDocumento(RegraDeComprovacao regra, IReadOnlyList<GrupoDeComprovacao> ancestrais, string? repetido)
    {
        if (repetido is null)
        {
            _documentos.Add(Avaliado(regra, ancestrais, null, resultado.SituacoesPorExigencia.GetValueOrDefault(regra.DocumentoExigido!.Id), null));
            return;
        }

        AvaliacaoGrupo? grupo = grupos.GetValueOrDefault(repetido);
        if (grupo?.Visivel == Ternario.Indeterminado)
        {
            _documentos.Add(Avaliado(regra, ancestrais, repetido, StatusResolucaoExigencia.AguardandoDados, null));
            return;
        }

        ColetarOcorrencias(regra, ancestrais, repetido, grupo);
    }

    private void ColetarOcorrencias(RegraDeComprovacao regra, IReadOnlyList<GrupoDeComprovacao> ancestrais, string repetido, AvaliacaoGrupo? grupo)
    {
        List<DocumentoAvaliado> porOcorrencia = [.. resultado.SituacoesDeExigenciaPorOcorrencia
            .Where(s => s.DocumentoExigidoId == regra.DocumentoExigido!.Id)
            .Select(s => Avaliado(regra, ancestrais, repetido, s.Situacao, s.OcorrenciaId))];
        if (porOcorrencia.Count > 0)
        {
            _documentos.AddRange(porOcorrencia);
            return;
        }

        // Grupo pendente mantém a exigência indeterminada; só grupo oculto ou lista vazia válida a descartam.
        _documentos.Add(Avaliado(regra, ancestrais, repetido,
            grupo?.Estado == EstadoDado.Indeterminado ? StatusResolucaoExigencia.AguardandoDados : StatusResolucaoExigencia.NaoExigida,
            null));
    }
}
