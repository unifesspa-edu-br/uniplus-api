namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;
using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Xunit;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

public sealed class ConferenciaDasCondicoesDosItensDasBancasTests
{
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("banca").Value;

    private static ItemDeConferencia Item(string chave, params string[] dados)
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([.. dados.Select(dado =>
            (0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!))]).Value!;
        return ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, "Verificar", 1, predicado);
    }

    private static ConfiguracaoDeclarada Configuracao(bool etapa, params ItemDeConferencia[] itens)
    {
        BancaRequerida bancaDaFase = BancaRequerida.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental));
        FaseCronograma fase = (new ModeloDeFase("INSCRICAO", 1) { ColetaInscricao = true, Bancas = etapa ? [] : [bancaDaFase] }).Adotada();
        FaseCronograma posterior = new ModeloDeFase("HABILITACAO", 2).Adotada();
        EtapaProcesso[] etapas = etapa ? [(EtapaNaFase("INSCRICAO") with { Bancas = [bancaDaEtapa] }).Adotada()] : [];
        ConfiguracaoDeclarada configuracao = DeclaracoesAdotadasDeTeste.Lida([fase, posterior], etapas, OrigemNoDocumento.Identidade);
        ConferenciasDasBancasPorChave conferencias = new([new(Chave, null, itens)]);
        return configuracao.ComConferenciasDasBancas(etapa ? null : conferencias, etapa ? conferencias : null);
    }

    private static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, params string[] conhecidos)
    {
        Dictionary<string, string> fases = conhecidos.ToDictionary(static dado => dado, static _ => "HABILITACAO", StringComparer.Ordinal);
        CatalogoDosDadosCitados catalogo = new(fases, [], new Dictionary<string, IReadOnlyCollection<string>>());
        ConhecimentoDosDados conhecimento = new([], catalogo, configuracao.Cronograma.CronogramaFases);
        return ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, conhecidos.ToHashSet(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false, "fases[0].bancasRequeridas[0]")]
    [InlineData(true, "etapas[0].bancas[0]")]
    public void DadoDeFasePosterior_RecusaNoItem(bool etapa, string campo)
    {
        IReadOnlyList<FieldError> recusas = Conferir(Configuracao(etapa, Item("item", "dado")), "dado");
        FieldError recusa = recusas.Should().ContainSingle().Which;
        recusa.Field.Should().Be($"{campo}.itensDeConferencia[0].condicoes[0][0].codigoDoDado");
        recusa.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
    }

    [Fact]
    public void DesconhecidoEOmissaoDeCondicoes_NaoRecusam()
    {
        ItemDeConferencia semCondicoes = ItemDeConferencia.Criar(ChaveLocal.Criar("geral").Value, "Verificar", 1);
        Conferir(Configuracao(false, semCondicoes, Item("vazio"), Item("desconhecido", "ausente"))).Should().BeEmpty();
    }

    [Fact]
    public void DadosPosteriores_AcumulamNaOrdem()
    {
        IReadOnlyList<FieldError> recusas = Conferir(Configuracao(false, Item("primeiro", "a", "b")), "a", "b");
        recusas.Select(static recusa => recusa.Origem).Should().Equal("a", "b");
    }
    [Fact]
    public void DadoConhecidoNaFase_Aceita()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(false, Item("item", "dado"));
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["dado"] = "INSCRICAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>());
        ConhecimentoDosDados conhecimento = new([], catalogo, configuracao.Cronograma.CronogramaFases);
        ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" }).Should().BeEmpty();
    }

    [Fact]
    public void DadoDeFormularioPosterior_Recusa()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(false, Item("item", "dado"));
        FaseCronograma posterior = configuracao.Cronograma.CronogramaFases[^1];
        FormularioDeclarado formulario = ColetaDeTeste.Obrigatorio("HABILITACAO", posterior);
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(formulario, "dado")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" })
            .Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    private static (ConfiguracaoDeclarada Configuracao, FormularioDeclarado Formulario) PreAnalise(bool vinculada)
    {
        FaseCronograma fase = (new ModeloDeFase("INSCRICAO", 1) { ColetaInscricao = true }).Adotada();
        FaseCronograma posterior = new ModeloDeFase("HABILITACAO", 2).Adotada();
        ModeloDeEtapa modelo = EtapaNaFase("HABILITACAO") with { Bancas = [BancaDaEtapa.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental))] };
        IdentificacaoDaEtapa identificacao = modelo.Identificacao() with { PreAnalise = new(vinculada ? fase.Chave.Valor : null, null, null) };
        EtapaProcesso etapa = EtapaProcesso.Adotar(ChaveLocal.Criar("conferencia").Value, identificacao, modelo.Avaliacao(), [],
            new(null, null), new([], [], null), modelo.Bancas);
        FormularioDeclarado declarado = ColetaDeTeste.Obrigatorio("FORMULARIO", fase);
        FormularioProcesso formulario = FormularioProcesso.Proposto(declarado, []);
        EtapaProcesso analise = ApoioDosVinculosDePreAnalise.Analise("analise", 2, "conferencia");
        ConfiguracaoDeclarada anterior = DeclaracoesAdotadasDeTeste.Lida([fase, posterior], [etapa, analise], OrigemNoDocumento.Identidade);
        return (ComFormularioECondicao(anterior, formulario), declarado);
    }

    private static ConfiguracaoDeclarada ComFormularioECondicao(ConfiguracaoDeclarada anterior, FormularioProcesso formulario)
    {
        ColetaDeclarada coleta = new([], [], [formulario], [], [], [], null);
        ConfiguracaoDeclarada configuracao = new(anterior.Identidade, anterior.Cronograma, anterior.Avaliacao, anterior.Vagas, anterior.Exigencias, coleta, anterior.DivulgacaoETaxa);
        return configuracao.ComConferenciasDasBancas(null, new([new(Chave, null, [Item("item", "dado")])]));
    }

    [Fact]
    public void PreAnalise_DadoDoFormularioProdutor_Aceita()
    {
        (ConfiguracaoDeclarada configuracao, FormularioDeclarado formulario) = PreAnalise(true);
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(formulario, "dado")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" }).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PreAnalise_DadoDeFormularioPosterior_RecusaSomenteQuandoVinculada(bool vinculada)
    {
        (ConfiguracaoDeclarada configuracao, _) = PreAnalise(vinculada);
        FormularioDeclarado posterior = ColetaDeTeste.Obrigatorio("POSTERIOR", configuracao.Cronograma.CronogramaFases[^1]);
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(posterior, "dado")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        IReadOnlyList<FieldError> recusas = ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" });
        if (!vinculada) { recusas.Should().BeEmpty(); return; }
        FieldError recusa = recusas.Should().ContainSingle().Which;
        recusa.Field.Should().Be("etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].codigoDoDado");
        recusa.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

}
