namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Exigencias;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>Confere as regras e reúne as recusas antes de consultar cadastros externos.</summary>
internal static class EscritaDasRegrasDeComprovacao
{
    public static List<RegraInformadaConferida> Conferir(IReadOnlyList<RegraDeComprovacaoInformada> regras, IEnumerable<GrupoColetado> grupos) =>
        Conferir(regras, new HashSet<string>(grupos.Select(static grupo => grupo.Codigo), StringComparer.Ordinal), CaminhosDasExigencias.ListaDasRegrasNoPedido, RepeticaoDaRegra.SemRepeticao);

    private static List<RegraInformadaConferida> Conferir(IReadOnlyList<RegraDeComprovacaoInformada> regras, IReadOnlySet<string> grupos, string caminho, RepeticaoDaRegra repeticaoDoGrupoQueContem) =>
        [.. regras.Select((regra, indice) => ConferirRegra(regra, grupos, $"{caminho}[{indice}]", indice, repeticaoDoGrupoQueContem))];

    private static RegraInformadaConferida ConferirRegra(RegraDeComprovacaoInformada regra, IReadOnlySet<string> grupos, string caminho, int indice, RepeticaoDaRegra repeticaoDoGrupoQueContem)
    {
        DeclaracaoDaRegraDeComprovacao declaracao = DeclaracaoDaRegraDeComprovacao.Interpretar(regra.Forma, regra.Documento is not null, regra.Itens?.Count ?? 0,
            regra.QuantidadeMinima(), regra.ConsequenciaDoDescumprimentoDoGrupo(), regra.BasesLegaisDoGrupo().Count > 0, DistincaoDe(regra));
        List<FieldError> recusas = [.. declaracao.Recusas.Select(erro => Contextualizar(erro, caminho, indice))];
        recusas.AddRange(FormaDaRegra(regra, declaracao.Forma).Select(erro => erro.NoCaminhoDe(caminho)));
        recusas.AddRange(ReenvioDaRegra(regra, declaracao.Forma).Select(erro => erro.NoCaminhoDe(caminho)));
        DomainError? repeticao = ValidadorRepeticaoPorGrupo.RecusarGrupoInexistente(regra.GrupoDoFormularioParaRepeticao, grupos);
        if (repeticao is not null)
        {
            recusas.Add(Contextualizar(new FieldError("grupoDoFormularioParaRepeticao", repeticao), caminho, indice));
        }
        RepeticaoDaRegra estado = repeticaoDoGrupoQueContem.Avancar(regra.GrupoDoFormularioParaRepeticao, repeticao is not null);
        return new(regra, declaracao, caminho, indice, recusas, estado, Conferir(regra.Itens ?? [], grupos, $"{caminho}.itens", estado));
    }

    public static List<RegraDeComprovacaoInformada> RegrasDeDocumentoConferidas(IEnumerable<RegraInformadaConferida> regras) =>
        [.. Percorrer(regras).Where(static r => r.Declaracao.Forma == FormaDeComprovacao.Documento && r.Entrada.Documento is not null)
            .Select(static r => r.Entrada with { Itens = null })];

    public static List<RegraDeComprovacaoInformada> RegrasParaLeituraDeFatos(IEnumerable<RegraInformadaConferida> regras) =>
        [.. Percorrer(regras).Where(static r => r.Declaracao.Forma == FormaDeComprovacao.Documento && r.Entrada.Documento is not null && !r.Repeticao.Recusada)
            .Select(static r => r.Entrada with { Itens = null })];

    private static IEnumerable<RegraInformadaConferida> Percorrer(IEnumerable<RegraInformadaConferida> regras)
    {
        foreach (RegraInformadaConferida regra in regras)
        {
            yield return regra;
            foreach (RegraInformadaConferida item in Percorrer(regra.Itens))
            {
                yield return item;
            }
        }
    }

    private static FieldError Contextualizar(FieldError erro, string caminho, int indice) =>
        (erro with { Field = CampoDaDeclaracao(erro.Field) }).NoCaminhoDe(caminho) with
        {
            Error = erro.Error with { Message = $"No item {indice + 1} da lista: {erro.Error.Message}" },
        };

    private static string? CampoDaDeclaracao(string? campo) => campo switch
    {
        "quantidadeMinima" => "cardinalidade.quantidadeMinima",
        "criterioDeDistincao" => "cardinalidade.distincao.criterioDeDistincao",
        "dataReferencia" => "cardinalidade.distincao.dataReferencia",
        "ocorrenciasEsperadas" => "cardinalidade.distincao.ocorrenciasEsperadas",
        "consequenciaDoDescumprimento" => "indeferimento.consequenciaDoDescumprimento",
        "basesLegais" => "indeferimento.basesLegais",
        _ => campo,
    };

    private static IEnumerable<FieldError> ReenvioDaRegra(RegraDeComprovacaoInformada regra, FormaDeComprovacao? forma) =>
        forma is { } reconhecida && CombinacaoDoGrupo.RecusaDoReenvio(reconhecida, regra.Indeferimento?.AbrePrazoParaReenvio) is { } recusa
            ? [new("indeferimento.abrePrazoParaReenvio", recusa)] : [];

    private static List<FieldError> FormaDaRegra(RegraDeComprovacaoInformada regra, FormaDeComprovacao? forma)
    {
        bool ehRegraDeDocumento = forma == FormaDeComprovacao.Documento;
        List<FieldError> erros = ehRegraDeDocumento && regra.Documento is { } documento
            ? FormaDoDocumento(documento).Select(erro => erro.NoCaminhoDe("documento")).ToList() : [];
        IReadOnlyList<BaseLegalInput> basesLegais = ehRegraDeDocumento ? regra.Documento?.BasesLegais() ?? [] : regra.BasesLegaisDoGrupo();
        for (int indice = 0; indice < basesLegais.Count; indice++)
        {
            IEnumerable<FieldError> recusas = EscritaDasBasesLegais.ComIndice(FormaDaBaseLegal(basesLegais[indice], ehRegraDeDocumento), indice);
            erros.AddRange(ehRegraDeDocumento ? recusas.Select(erro => erro.NoCaminhoDe("documento")) : recusas);
        }

        return erros;
    }

    private static List<FieldError> FormaDoDocumento(ItemDocumentoExigidoInput documento) =>
    [
        .. EscritaDaExigencia.RecusaDaFase(documento.FaseId())
            .Concat(EscritaDaExigencia.RecusaDoCodigoDoFormulario(documento.FormularioCodigo()))
            .Concat(DocumentoExigido.ValidarFormaBasica(
                EscritaDaExigencia.AplicabilidadeDoToken(documento.Aplicabilidade()),
                documento.ConsequenciaDoDescumprimento(),
                documento.Condicoes().Count,
                documento.FatosComprovados,
                documento.Obrigatorio(),
                documento.AbrePrazoParaReenvio()))
            .Concat(RequisitosDoDocumento.ValidarTamanho(documento.TamanhoMaximoBytes()))
            .Select(EscritaDaExigencia.NoCaminhoDoPedido),
    ];

    private static List<FieldError> FormaDaBaseLegal(BaseLegalInput baseLegal, bool doDocumento) =>
        doDocumento
            ? DocumentoExigidoBaseLegal.ValidarFormaBasica(
                baseLegal.Referencia, EscritaDasBasesLegais.Abrangencia(baseLegal), EscritaDasBasesLegais.Situacao(baseLegal))
            : BaseLegalDaComprovacao.ValidarFormaBasica(
                baseLegal.Referencia, EscritaDasBasesLegais.Abrangencia(baseLegal), EscritaDasBasesLegais.Situacao(baseLegal));
    private static DistincaoDeclarada DistincaoDe(RegraDeComprovacaoInformada regra) =>
        DistincaoDeclarada.Interpretar(regra.Distincao()?.CriterioDeDistincao, regra.Distincao()?.DataReferencia, regra.Distincao()?.OcorrenciasEsperadas);

}
