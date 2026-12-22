namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DistribuicaoDosCadastrosNoEnvelopeTests
{
    private const string Limite = "limiteDeCadastrosPorAvaliador";
    private const string Forma = "formaDeAtribuicaoAosAvaliadores";
    private const string Criterio = "criterioDeAtribuicaoDoRecurso";

    [Fact]
    public void BancaDaFase_Declarada_VoltaIgualPeloEnvelope()
    {
        JsonObject fase = Fase(3, FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        banca[Limite]!.GetValue<int>().Should().Be(3);
        banca[Forma]!.GetValue<string>().Should().Be("ESCOLHA_DO_AVALIADOR");
        LeitorEnvelope leitor = new();
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Distribuicao.LimiteDeCadastrosPorAvaliador, lida.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((3, FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador));
    }

    [Fact]
    public void BancaDaFase_Ausente_EscreveNuloExplicitoELeAusente()
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        banca.ContainsKey(Limite).Should().BeTrue();
        banca.ContainsKey(Forma).Should().BeTrue();
        banca[Limite].Should().BeNull();
        banca[Forma].Should().BeNull();
        LeitorEnvelope leitor = new();
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Distribuicao.LimiteDeCadastrosPorAvaliador, lida.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Fact]
    public void BancaDaEtapa_Declarada_VoltaIgualPeloEnvelope()
    {
        JsonObject etapas = Etapas(2, FormaDeAtribuicaoAosAvaliadores.Manual);
        LeitorEnvelope leitor = new();
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Distribuicao.LimiteDeCadastrosPorAvaliador, lida.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((2, FormaDeAtribuicaoAosAvaliadores.Manual));
    }

    [Fact]
    public void BancaDaEtapa_Ausente_EscreveNuloExplicitoELeAusente()
    {
        JsonObject etapas = Etapas(null, null);
        JsonObject banca = etapas["etapas"]![0]!["bancas"]![0]!.AsObject();
        banca.ContainsKey(Limite).Should().BeTrue();
        banca.ContainsKey(Forma).Should().BeTrue();
        LeitorEnvelope leitor = new();
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Distribuicao.LimiteDeCadastrosPorAvaliador, lida.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Theory]
    [InlineData(Limite)]
    [InlineData(Forma)]
    public void BancaDaFase_ChaveAusenteNaVersaoAtual_EhMalformada(string chave)
    {
        JsonObject fase = Fase(3, FormaDeAtribuicaoAosAvaliadores.Manual);
        fase["bancasRequeridas"]![0]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave);
    }

    [Theory]
    [InlineData(Limite)]
    [InlineData(Forma)]
    public void BancaDaFase_ChaveNovaNaVersaoAnterior_EhMalformada(string chave)
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        banca.Remove(chave == Limite ? Forma : Limite);
        SemAsChavesDasOutrasDeclaracoes(banca);
        LeitorEnvelope leitor = new("0.0.59");
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void BancaDaFase_VersaoAnteriorSemAsChaves_LeComoAusente()
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        banca.Remove(Limite);
        banca.Remove(Forma);
        SemAsChavesDasOutrasDeclaracoes(banca);
        LeitorEnvelope leitor = new("0.0.59");
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Distribuicao.LimiteDeCadastrosPorAvaliador, lida.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Fact]
    public void BancaDaEtapa_ChaveNovaNaVersaoAnterior_EhMalformada()
    {
        JsonObject etapas = Etapas(null, null);
        EnvelopeDaVersao0060ComDeclaracoesNulas.RetirarAsChavesNovasDaEtapa(etapas["etapas"]![0]!.AsObject());

        JsonObject banca = etapas["etapas"]![0]!["bancas"]![0]!.AsObject();
        banca.Remove(Forma);
        SemAsChavesDasOutrasDeclaracoes(banca);
        LeitorEnvelope leitor = new("0.0.59");
        LeituraDasEtapas.LerEtapas(leitor, etapas);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Limite);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void BancaDaFase_LimiteNaoPositivoNoEnvelope_EhMalformada(int limite)
    {
        JsonObject fase = Fase(3, null);
        fase["bancasRequeridas"]![0]![Limite] = limite;
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Limite);
    }

    [Fact]
    public void BancaDaFase_FormaForaDoVocabulario_EhMalformada()
    {
        JsonObject fase = Fase(3, FormaDeAtribuicaoAosAvaliadores.Manual);
        fase["bancasRequeridas"]![0]![Forma] = "SORTEIO";
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
    }

    [Theory]
    [InlineData(Limite)]
    [InlineData(Forma)]
    public void BancaDaFase_DistribuicaoInvalida_NaoRetornaBanca(string chave)
    {
        JsonObject fase = Fase(3, FormaDeAtribuicaoAosAvaliadores.Manual);
        fase["bancasRequeridas"]![0]![chave] = chave == Limite ? JsonValue.Create(0) : JsonValue.Create("DESCONHECIDA");
        LeitorEnvelope leitor = new();
        List<BancaRequerida> bancas = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas;
        bancas.Should().BeEmpty();
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain($"fase.bancasRequeridas[0].{chave}");
    }

    [Theory]
    [InlineData(Limite)]
    [InlineData(Forma)]
    public void BancaDaEtapa_DistribuicaoInvalida_NaoRetornaEtapa(string chave)
    {
        JsonObject etapas = Etapas(3, FormaDeAtribuicaoAosAvaliadores.Manual);
        etapas["etapas"]![0]!["bancas"]![0]![chave] = chave == Limite ? JsonValue.Create(0) : JsonValue.Create("DESCONHECIDA");
        LeitorEnvelope leitor = new();
        IReadOnlyList<EtapaProcesso> lidas = LeituraDasEtapas.LerEtapas(leitor, etapas);
        lidas.Should().BeEmpty();
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain($"etapas[0].bancas[0].{chave}");
    }

    [Fact]
    public void Declaracao_Diferente_MudaOResumoDoEnvelope()
    {
        JsonObject fase = Fase(3, FormaDeAtribuicaoAosAvaliadores.Manual);
        JsonObject outra = fase.DeepClone().AsObject();
        outra["bancasRequeridas"]![0]![Limite] = 4;
        PerfilCanonicoV1 perfil = PerfilCanonicoV1.Instancia;
        perfil.HashHex(perfil.Serializar(outra)).Should().NotBe(perfil.HashHex(perfil.Serializar(fase)));
    }

    private static JsonObject Fase(int? limite, FormaDeAtribuicaoAosAvaliadores? forma)
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), []);
        banca.DeclararDistribuicaoDosCadastros(limite, forma is { } f ? f.Codigo() : null, null, "Análise documental 1");
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "SELECAO", OrigemDataFase.NoEdital, false, false, false, false);
        FaseCronograma fase = FaseCronograma.Reidratar(ChaveLocal.Criar("fase").Value, Guid.NewGuid(), origem,
            new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [banca]);
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(ApoioDasIdentidadesDasBancasNoEnvelope.SerializarFase(fase)))!.AsObject();
    }

    private static JsonObject Etapas(int? limite, FormaDeAtribuicaoAosAvaliadores? forma)
    {
        ProcessoSeletivo processo = ProcessoComEtapaBuilder.Criar();
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave(), Tipo());
        banca.DeclararDistribuicaoDosCadastros(limite, forma is { } f ? f.Codigo() : null, null, "Análise documental 1");
        processo.Etapas.Single().DefinirBancas([banca]);
        JsonObject documento = new() { ["etapas"] = ApoioDasIdentidadesDasBancasNoEnvelope.SerializarEtapas(processo) };
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(documento))!.AsObject();
    }

    [Theory(DisplayName = "O critério de atribuição do recurso volta igual do documento congelado, na fase e na etapa")]
    [InlineData("PREFERIR_QUEM_AVALIOU", CriterioDeAtribuicaoDoRecurso.PreferirQuemAvaliou)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador)]
    [InlineData("SEM_PREFERENCIA", CriterioDeAtribuicaoDoRecurso.SemPreferencia)]
    [InlineData(null, null)]
    public void Criterio_NaVersaoAtual_VoltaIgual(string? codigo, CriterioDeAtribuicaoDoRecurso? esperado)
    {
        JsonObject fase = Fase(null, null);
        fase["bancasRequeridas"]![0]![Criterio] = codigo;
        JsonObject etapas = Etapas(null, null);
        etapas["etapas"]![0]!["bancas"]![0]![Criterio] = codigo;
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single().Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
        LeituraDasEtapas.LerEtapas(leitor, etapas).Single().Bancas.Single().Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
        leitor.Falhou.Should().BeFalse();
    }

    [Fact(DisplayName = "A versão atual exige a chave do critério, mesmo nula")]
    public void Criterio_ChaveAusenteNaVersaoAtual_EhMalformado()
    {
        JsonObject fase = Fase(null, null);
        fase["bancasRequeridas"]![0]!.AsObject().Remove(Criterio).Should().BeTrue();
        ErroDaLeitura(new(), fase).Should().Contain(Criterio);
    }

    [Fact(DisplayName = "A versão 0.0.66 recusa a chave do critério")]
    public void Criterio_ChaveNaVersaoAnterior_EhMalformado() =>
        ErroDaLeitura(new("0.0.66"), Fase(null, null)).Should().Contain(Criterio).And.Contain("não pertence a esta versão");

    [Fact(DisplayName = "A versão 0.0.66 sem a chave é lida com o critério ausente")]
    public void Criterio_VersaoAnteriorSemAChave_LeComoAusente()
    {
        JsonObject fase = Fase(2, FormaDeAtribuicaoAosAvaliadores.Manual);
        fase["bancasRequeridas"]![0]!.AsObject().Remove(Criterio);
        LeitorEnvelope leitor = new("0.0.66");
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Distribuicao.FormaDeAtribuicaoAosAvaliadores, lida.Distribuicao.CriterioDeAtribuicaoDoRecurso).Should().Be((FormaDeAtribuicaoAosAvaliadores.Manual, null));
    }

    private static string ErroDaLeitura(LeitorEnvelope leitor, JsonObject fase)
    {
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        return leitor.Erro.Message;
    }

    private static void SemAsChavesDasOutrasDeclaracoes(JsonObject banca)
    {
        foreach (string chave in SessaoELiberacaoDaBancaNoEnvelope.Chaves.Concat(ConferenciaDaBancaNoEnvelope.Chaves).Append(ImpedimentoDeQuemAvaliouNoEnvelope.Chave).Append(DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio))
        {
            banca.Remove(chave);
        }
    }

    private static ChaveLocal Chave() => ChaveLocal.Criar("banca").Value;

    private static TipoDeBancaCopiado Tipo() => new(Guid.NewGuid(), TipoDeBanca.AnaliseDocumental, "Banca", PapelDaBanca.AvaliaOMerito, false, false, []);
}
