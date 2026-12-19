namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

/// <summary>
/// O motivo publicado pode sair antes de começar a avaliação; o motivo novo entra com justificativa antes da avaliação na
/// fase ou a etapa (UNI-REQ-0124, UNI-REQ-0285).
/// </summary>
public sealed class ConferenciaDosMotivosDaRetificacaoTests
{
    [Fact]
    public void Conferir_LugarRetiradoComAvaliacaoIniciada_NaoRecusaMotivo()
    {
        MotivoComLugar motivo = new(new MotivoNoDocumento(0, "fase", null, "TIPO", "A", null), LugarDaDecisao.DaFase(FaseDeIsencao));
        MudancaNosMotivos mudanca = new([], [], []) { DoLugarRetirado = [motivo] };

        ConferenciaDosMotivosDaRetificacao.Conferir(mudanca, Andamento(ComAAvaliacaoIniciadaNaFase(FaseDeIsencao))).Should().BeEmpty();
    }

    private const string Justificativa = "Ajuste pedido pela comissão.";

    private static readonly Guid FaseDeIsencao = Guid.CreateVersion7();
    private static readonly Guid OutraFase = Guid.CreateVersion7();
    private static readonly Guid EtapaDeAnalise = Guid.CreateVersion7();
    private static readonly Guid EtapaIrma = Guid.CreateVersion7();

    private static MotivoDoDocumento Motivo(string codigo, LugarDaDecisao? lugar = null, string? justificativa = null) =>
        new(Guid.CreateVersion7(), lugar ?? LugarDaDecisao.DaFase(FaseDeIsencao), TipoMotivoDeDecisao.IsencaoDaTaxa, codigo, justificativa);

    private static MotivoDoDocumento ComoNovo(MotivoDoDocumento motivo, string? justificativa) => motivo with { Justificativa = justificativa };

    private static AndamentoDasFases Andamento(FasesIniciadas? iniciadas = null) =>
        new([], [], new DadosDaExecucao { Instante = Instante, FasesIniciadas = iniciadas ?? FasesIniciadas.Nenhuma, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });

    private static FasesIniciadas ComAAvaliacaoIniciadaNaFase(Guid tipoFaseOrigemId) =>
        new([KeyValuePair.Create(tipoFaseOrigemId, (Guid?)null)], fasesProdutoras: [tipoFaseOrigemId]);

    private static FasesIniciadas ComAEtapaIniciada(Guid etapaId) =>
        new([], etapas: [new EtapaIniciada(etapaId, "Análise", NaVersaoVigente: true)]);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(IReadOnlyList<FieldError> recusas) =>
        recusas.Select(static r => (r.Field, r.Error.Code));

    private static IReadOnlyList<FieldError> Conferir(IReadOnlyList<MotivoDoDocumento> publicados, IReadOnlyList<MotivoDoDocumento> enviados, AndamentoDasFases andamento)
    {
        static bool MesmaIdentidade(MotivoDoDocumento a, MotivoDoDocumento b) => a.Lugar == b.Lugar && a.Tipo == b.Tipo && a.Codigo == b.Codigo;
        static MotivoComLugar Resolver(MotivoDoDocumento m, int posicao) => new(new MotivoNoDocumento(posicao, null, null, m.Tipo.Codigo(), m.Codigo, m.Justificativa), m.Lugar);
        MudancaNosMotivos mudanca = new(
            [.. enviados.Select((m, i) => (Motivo: m, Posicao: i)).Where(p => !publicados.Any(a => MesmaIdentidade(a, p.Motivo))).Select(p => Resolver(p.Motivo, p.Posicao))],
            [.. publicados.Where(a => !enviados.Any(m => MesmaIdentidade(a, m))).Select((m, i) => Resolver(m, i))], []);
        return ConferenciaDosMotivosDaRetificacao.Conferir(mudanca, andamento);
    }

    [Theory(DisplayName = "O motivo novo com justificativa nula ou só de espaços é recusado")]
    [InlineData(null)]
    [InlineData("   ")]
    public void MotivoNovo_JustificativaSemTexto_Recusa(string? justificativa)
    {
        MotivoDoDocumento novo = Motivo("NOVO", justificativa: justificativa);

        Conferir([], [novo], Andamento()).Should().ContainSingle()
            .Which.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.JustificativaObrigatoria);
    }

    [Fact(DisplayName = "O motivo publicado pode sair antes da avaliação")]
    public void MotivoPublicado_RetiradoAntesDaAvaliacao_Aceita()
    {
        MotivoDoDocumento publicado = Motivo("ISENCAO_NAO_COMPROVOU");

        Conferir([publicado], [], Andamento()).Should().BeEmpty();
        Recusas(Conferir([publicado], [], Andamento(ComAAvaliacaoIniciadaNaFase(FaseDeIsencao)))).Should().Equal(
            ("/motivosDeDecisao", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada));
    }

    [Fact(DisplayName = "O motivo ainda não publicado pode sair do documento antes do envio")]
    public void MotivoNovo_RetiradoAntesDoEnvio_NaoRecusa()
    {
        MotivoDoDocumento publicado = Motivo("PUBLICADO");
        MotivoDoDocumento novo = Motivo("NOVO", justificativa: Justificativa);
        List<MotivoDoDocumento> documento = [publicado, novo];
        Conferir([publicado], documento, Andamento()).Should().BeEmpty();

        documento.Remove(novo).Should().BeTrue();

        Conferir([publicado], documento, Andamento()).Should().BeEmpty();
        documento.Should().Equal(publicado);
    }

    [Fact(DisplayName = "O motivo publicado mantido, com ou sem avaliação iniciada, não é recusado")]
    public void MotivoPublicado_Mantido_NaoRecusa()
    {
        MotivoDoDocumento publicado = Motivo("ISENCAO_NAO_COMPROVOU");

        Conferir([publicado], [publicado], Andamento(ComAAvaliacaoIniciadaNaFase(FaseDeIsencao))).Should().BeEmpty();
    }

    [Fact(DisplayName = "O motivo novo com justificativa, antes de começar a avaliação no lugar, entra")]
    public void MotivoNovo_AntesDaAvaliacao_Entra()
    {
        Conferir([], [Motivo("NOVO", justificativa: Justificativa)], Andamento()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O motivo novo sem justificativa é recusado, e a justificativa e o início da avaliação são recusados")]
    public void MotivoNovo_SemJustificativa_Recusa()
    {
        FasesIniciadas iniciadas = ComAAvaliacaoIniciadaNaFase(FaseDeIsencao);

        Recusas(Conferir([], [Motivo("NOVO"), Motivo("OUTRO")], Andamento(iniciadas))).Should().Equal(
            ("/motivosDeDecisao/0/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaObrigatoria),
            ("/motivosDeDecisao/1/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaObrigatoria),
            ("/motivosDeDecisao/0", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada),
            ("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada));
    }

    [Fact(DisplayName = "A justificativa com caractere nulo ou acima do tamanho é recusada pelo domínio")]
    public void MotivoNovo_JustificativaInvalida_Recusa()
    {
        AndamentoDasFases andamento = Andamento();

        Recusas(Conferir([], [Motivo("NULO", justificativa: "Norma\0nova")], andamento)).Should().Equal(
            ("/motivosDeDecisao/0/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaCaractereInvalido));
        Recusas(Conferir(
            [], [Motivo("LONGO", justificativa: new string('j', ConferenciaDosMotivosDaRetificacao.JustificativaMaxLength + 1))], andamento)).Should().Equal(
            ("/motivosDeDecisao/0/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaTamanho));
        Conferir(
            [], [Motivo("NO_LIMITE", justificativa: new string('j', ConferenciaDosMotivosDaRetificacao.JustificativaMaxLength))], andamento).Should().BeEmpty();
    }

    [Fact(DisplayName = "O motivo novo na fase cuja avaliação começou é recusado; na fase em que ela não começou, entra")]
    public void MotivoNovo_NaFaseIniciada_Recusa()
    {
        MotivoDoDocumento naFaseIniciada = Motivo("NOVO", justificativa: Justificativa);
        MotivoDoDocumento emOutraFase = Motivo("NOVO", LugarDaDecisao.DaFase(OutraFase), Justificativa);
        AndamentoDasFases andamento = Andamento(ComAAvaliacaoIniciadaNaFase(FaseDeIsencao));

        Recusas(Conferir([], [naFaseIniciada], andamento)).Should().Equal(
            ("/motivosDeDecisao/0", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada));
        Conferir([], [emOutraFase], andamento).Should().BeEmpty();
    }

    [Fact(DisplayName = "O motivo novo na etapa que já começou é recusado; na etapa irmã que ainda não começou, entra")]
    public void MotivoNovo_NaEtapaIniciada_Recusa()
    {
        MotivoDoDocumento naEtapaIniciada = Motivo("NOVO", LugarDaDecisao.DaEtapa(EtapaDeAnalise), Justificativa);
        MotivoDoDocumento naEtapaIrma = Motivo("NOVO", LugarDaDecisao.DaEtapa(EtapaIrma), Justificativa);
        AndamentoDasFases andamento = Andamento(ComAEtapaIniciada(EtapaDeAnalise));

        Recusas(Conferir([], [naEtapaIniciada], andamento)).Should().Equal(
            ("/motivosDeDecisao/0", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada));
        Conferir([], [naEtapaIrma], andamento).Should().BeEmpty();
    }

    [Fact(DisplayName = "As retiradas vêm antes das inclusões, cada grupo em ordem de código, e acumulam")]
    public void Recusas_AcumulamEmOrdem()
    {
        MotivoDoDocumento b = Motivo("B_PUBLICADO");
        MotivoDoDocumento a = Motivo("A_PUBLICADO");

        Recusas(Conferir([b, a], [Motivo("Z_NOVO"), ComoNovo(Motivo("M_NOVO"), null)], Andamento(ComAAvaliacaoIniciadaNaFase(FaseDeIsencao)))).Should().Equal(
            ("/motivosDeDecisao", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada),
            ("/motivosDeDecisao", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada),
            ("/motivosDeDecisao/1/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaObrigatoria),
            ("/motivosDeDecisao/0/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaObrigatoria),
            ("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada),
            ("/motivosDeDecisao/0", MotivoDeDecisaoErrorCodes.AvaliacaoIniciada));
    }

    [Theory]
    [InlineData(null, MotivoDeDecisaoErrorCodes.JustificativaObrigatoria)]
    [InlineData("inválida\0", MotivoDeDecisaoErrorCodes.JustificativaCaractereInvalido)]
    public void Inclusao_SemLugarEComJustificativaInvalida_AcumulaRecusas(string? justificativa, string codigo)
    {
        MotivoNoDocumento motivo = new(0, "fase_inexistente", null, "ISENCAO_DA_TAXA", "NOVO", justificativa);
        MudancaNosMotivos mudanca = new([], [], [motivo]);

        Recusas(ConferenciaDosMotivosDaRetificacao.Conferir(mudanca, Andamento())).Should().Equal(
            ("/motivosDeDecisao/0/justificativaDaInclusao", codigo),
            ("/motivosDeDecisao/0/faseChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada));
    }

    [Fact(DisplayName = "O motivo se identifica pelo lugar, tipo e código: outro código é outro motivo")]
    public void Identidade_MesmaOrigemNoMesmoLugar_OutrosDados()
    {
        MotivoDoDocumento publicado = Motivo("ISENCAO_NAO_COMPROVOU");

        Conferir([publicado], [publicado with { Codigo = "RENOMEADO", Justificativa = Justificativa }], Andamento()).Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma origem em outro lugar é outro motivo: sai do lugar da base e entra no novo")]
    public void Identidade_MesmaOrigemEmOutroLugar_SaiEEntra()
    {
        MotivoDoDocumento publicado = Motivo("ISENCAO_NAO_COMPROVOU");
        MotivoDoDocumento movido = publicado with { Lugar = LugarDaDecisao.DaFase(OutraFase), Justificativa = Justificativa };

        Conferir([publicado], [movido], Andamento()).Should().BeEmpty();
    }

    [Fact]
    public void MesmaIdentidade_CamposDoDocumento_ComparaLugarTipoECodigo()
    {
        MotivoNoDocumento publicado = new(0, "fase", null, "TIPO", "CODIGO", "anterior");
        MudancaNosMotivos.MesmaIdentidade(publicado, publicado with { PosicaoNoDocumento = 9, JustificativaDaInclusao = "outra" }).Should().BeTrue();
        MudancaNosMotivos.MesmaIdentidade(publicado, publicado with { FaseChave = "outra" }).Should().BeFalse();
        MudancaNosMotivos.MesmaIdentidade(publicado, publicado with { TipoDeDecisaoCodigo = "OUTRO" }).Should().BeFalse();
        MudancaNosMotivos.MesmaIdentidade(publicado, publicado with { Codigo = "OUTRO" }).Should().BeFalse();
    }

    [Fact(DisplayName = "Origens distintas com o mesmo código e lugar representam o mesmo motivo")]
    public void Identidade_MesmoCodigoOrigensDistintas()
    {
        Conferir([Motivo("MESMO")], [Motivo("MESMO", justificativa: Justificativa)], Andamento()).Should().BeEmpty();
    }
}
