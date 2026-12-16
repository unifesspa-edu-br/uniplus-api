namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

public sealed class CoberturaDoPublicoDaEtapaTests
{
    private static readonly string[] Oferta = ["AC", "AC_PCD", "LB_PPI", "LB_PCD", "LB_Q", "LB_EP", "LI_PPI", "LI_PCD", "LI_EP", "LI_Q"];

    [Theory]
    [InlineData("LB_PPI,LI_PPI")]
    [InlineData("AC_PCD,LB_PCD,LI_PCD")]
    [InlineData("AC,AC_PCD,LB_PPI,LB_PCD,LB_Q,LB_EP,LI_PPI,LI_PCD,LI_EP,LI_Q")]
    public void Conferir_BancaAtendePublicoDaEtapa_NaoRecusa(string codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        string[] publico = codigos.Split(',');
        Conferir(publico, publico).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_HeteroidentificacaoSemLiPpi_IndicaModalidadeEEtapa()
    {
        FieldError causa = Conferir(["LB_PPI", "LI_PPI"], ["LB_PPI"]).Should().ContainSingle().Subject;
        causa.Field.Should().Be("etapas[0].bancas");
        causa.Error.Message.Should().Contain("LI_PPI").And.Contain("Heteroidentificação");
        causa.Error.Code.Should().Be(BancaErrorCodes.ModalidadeSemAtendimento);
    }

    [Fact]
    public void Conferir_HeteroidentificacaoComModalidadeForaDoPublico_IndicaPosicaoDeclarada()
    {
        FieldError causa = Conferir(["LB_PPI", "LI_PPI"], ["LI_PPI", "LB_PPI", "AC"]).Should().ContainSingle().Subject;
        causa.Field.Should().Be("etapas[0].bancas[0].modalidadesDaConvocacao[2]");
        causa.Error.Code.Should().Be(BancaErrorCodes.ModalidadeForaDoPublico);
        causa.Error.Message.Should().Contain("AC").And.Contain("Heteroidentificação");
    }

    [Fact]
    public void Conferir_EtapaSemCondicao_NaoConcluiExcesso() => Conferir(null, ["AC"]).Should().BeEmpty();

    [Fact]
    public void Conferir_EtapaSemCondicao_NaoConcluiFalta() => Conferir(null, ["LB_PPI"]).Should().BeEmpty();

    [Fact]
    public void Conferir_AnaliseDocumentalComDuasBancas_CobreTodaOferta()
    {
        ModeloDeFase fase = new("AVALIACAO", 1);
        BancaDaEtapa primeira = CriarBanca("primeira");
        BancaDaEtapa segunda = CriarBanca("segunda");
        EtapaDeclarada etapa = (EtapaNaFase("AVALIACAO", "Análise documental") with { Bancas = [primeira, segunda] }).Declarar() with { CondicaoDoPublico = Predicado(Oferta) };
        ConhecimentoDosDados conhecimento = new([], new(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>>()), [fase.Criar()]);
        ConferenciasDasBancasPorChave bancas = new([Conferencia(primeira, Oferta[..5]), Conferencia(segunda, Oferta[5..])]);
        ConferenciaDasCompetenciasDasBancas.Conferir(Fases(fase), new([etapa]), new([]), bancas, Oferta, conhecimento,
            DadosDeModalidadeDeTeste.Citados).Should().BeEmpty();
    }

    [Fact]
    public void Publico_DadoSemDescritor_FicaIndeterminado()
    {
        ModeloDeFase fase = new("AVALIACAO", 1);
        EtapaDeclarada etapa = EtapaNaFase("AVALIACAO", "Etapa").Declarar() with { CondicaoDoPublico = Predicado(["AC"]) };
        ConhecimentoDosDados conhecimento = new([], CatalogoDosDadosCitados.Vazio, [fase.Criar()]);
        DadoDoCatalogo dado = new("MODALIDADE", "Modalidade", TipoDoDado.Texto, QuantidadeDeValores.ValorUnico,
            OrigemDado.Calculado, "", null, EscopoDado.Candidato, true, [], true);
        DadoDoCandidatoCitado citado = new(dado, new CopiaDoItemNoCatalogo(OrigemValoresColeta.Catalogo, null, "", "", "", "", null));
        Dictionary<string, DadoDoCandidatoCitado> catalogo = new(StringComparer.Ordinal) { ["MODALIDADE"] = citado };
        ConferenciaDasCompetenciasDasBancas.Publico(etapa, Oferta, conhecimento, catalogo).Should().BeNull();
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.Etapas.Single().DefinirCondicaoDoPublico(Predicado(["AC"]));
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Com().ComDadosDoCandidato(catalogo).ComRegrasDo(processo);
        CausasQueImpedemCongelar.De(processo.Declaracao(), cadastros).Should().Contain(causa =>
            causa.Field == "etapas[0].condicaoDoPublico[0][0].valor" && causa.Error.Code == PredicadoDnfErrorCodes.ValorIncompativelComTipo);
    }

    private static ConferenciaDaBancaDeclarada Conferencia(BancaDaEtapa banca, string[] modalidades) =>
        new(banca.Chave, [.. modalidades.Select(codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.NewGuid()))], []);

    [Fact]
    public void Conferir_FasesEEtapas_OrdenaTodaSequenciaPorLugarEOferta()
    {
        ModeloDeFase fase = new("AVALIACAO", 1) { Bancas = [BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao, ChaveLocal.Criar("fase_banca").Value, true, [])] };
        BancaDaEtapa primeira = CriarBanca("primeira");
        BancaDaEtapa segunda = CriarBanca("segunda");
        EtapaDeclarada etapaUm = CriarEtapa(primeira, "Primeira");
        EtapaDeclarada etapaDois = CriarEtapa(segunda, "Segunda");
        ConhecimentoDosDados conhecimento = new([], new(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>>()), [fase.Criar()]);
        IReadOnlyList<FieldError> causas = ConferenciaDasCompetenciasDasBancas.Conferir(Fases(fase), new([etapaUm, etapaDois]),
            new([new(fase.Bancas[0].Chave, [], [])]), new([new(primeira.Chave, [], []), new(segunda.Chave, [], [])]),
            ["LB_PPI", "LI_PPI"], conhecimento, DadosDeModalidadeDeTeste.Citados);
        causas.Select(static causa => (causa.Field, Modalidade(causa))).Should().Equal(
            ("fases[0].bancasRequeridas", "LB_PPI"), ("fases[0].bancasRequeridas", "LI_PPI"),
            ("etapas[0].bancas", "LB_PPI"), ("etapas[0].bancas", "LI_PPI"),
            ("etapas[1].bancas", "LB_PPI"), ("etapas[1].bancas", "LI_PPI"));
    }

    private static string Modalidade(FieldError causa) => causa.Error.Message.Contains("'LB_PPI'", StringComparison.Ordinal) ? "LB_PPI" : "LI_PPI";

    private static BancaDaEtapa CriarBanca(string chave) => BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), BancasDeTeste.Regra());

    private static EtapaDeclarada CriarEtapa(BancaDaEtapa banca, string nome) =>
        (EtapaNaFase("AVALIACAO", nome) with { Bancas = [banca] }).Declarar() with { CondicaoDoPublico = Predicado(["LB_PPI", "LI_PPI"]) };

    private static IReadOnlyList<FieldError> Conferir(string[]? publico, string[] atendidas)
    {
        ModeloDeFase fase = new("AVALIACAO", 1);
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), BancasDeTeste.Regra());
        EtapaDeclarada etapa = (EtapaNaFase("AVALIACAO", "Heteroidentificação") with { Bancas = [banca] }).Declarar() with { CondicaoDoPublico = publico is null ? null : Predicado(publico) };
        ConhecimentoDosDados conhecimento = new([], new(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>>()), [fase.Criar()]);
        return ConferenciaDasCompetenciasDasBancas.Conferir(Fases(fase), new([etapa]), new([]),
            new([new(banca.Chave, [.. atendidas.Select(codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.NewGuid()))], [])]),
            Oferta, conhecimento, DadosDeModalidadeDeTeste.Citados);
    }

    private static PredicadoDnf Predicado(string[] publico) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [.. publico.Select((codigo, indice) => (indice, CondicaoDnf.Criar("MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement(codigo)).Value!))]).Value!;
}
