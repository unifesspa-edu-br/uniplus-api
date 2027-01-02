namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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

    [Theory]
    [InlineData("HABILITACAO", ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior)]
    [InlineData("INEXISTENTE", ProcessoSeletivoErrorCodes.FaseDoDadoForaDoCronograma)]
    [InlineData("INSCRICAO", DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso)]
    public void DadoForaDoProcesso_ConfereFaseAntesDaOrigem(string fase, string codigo)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(false, Item("item", "dado"));
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["dado"] = fase }, ["dado"], new Dictionary<string, IReadOnlyCollection<string>>());
        ConhecimentoDosDados conhecimento = new([], catalogo, configuracao.Cronograma.CronogramaFases);
        ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" })
            .Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
    }

    [Theory(DisplayName = "A condição de banca que cita dado enviado em parte não adotada não é recusada, mas fica sem conferência")]
    [InlineData(false)]
    [InlineData(true)]
    public void DadoEnviadoSemAdocao_NaoRecusaEFicaSemConferencia(bool etapa)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(etapa, Item("item", "dado"));
        ConhecimentoDosDados conhecimento = new([], CatalogoDosDadosCitados.Vazio with { DadosDeclarados = ["dado"] }, configuracao.Cronograma.CronogramaFases)
        { Origem = OrigemNoDocumento.DasPartesNaoAdotadas([], [], [new("dado", null, true)]) };

        ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" }).Should().BeEmpty();
        ConferenciaDasCondicoesDosItensDasBancas.AlgumaCitaDadoNaoLido(configuracao, conhecimento).Should().BeTrue();
        ConferenciaDasCondicoesDosItensDasBancas.AlgumaCitaDadoNaoLido(configuracao, conhecimento with { Origem = OrigemNoDocumento.Identidade }).Should().BeFalse();
    }

    [Fact]
    public void CondicaoDoSegundoItem_EntidadeForaDeOrdem_RecusaNaPosicaoDeclarada()
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(banca);
        IdentidadesDasBancasDeTeste.PrepararItensForaDeOrdem(identidade);
        ItemDeConferencia condicional = Item("b", "dado");
        identidade.ItensDeConferencia.Single(item => item.Chave.Valor == "b").Assumir(
            ItemDeConferencia.Criar(ChaveLocal.Criar("b").Value, "Verificar", 2, condicional.Predicado));
        IReadOnlyList<FieldError> recusas = Conferir(Configuracao(false, [.. identidade.ComoDeclarada().Itens]), "dado");
        recusas.Should().ContainSingle().Which.Field.Should().Be("fases[0].bancasRequeridas[0].itensDeConferencia[1].condicoes[0][0].codigoDoDado");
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
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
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
        if (!vinculada)
        {
            recusas.Should().BeEmpty();
            return;
        }

        FieldError recusa = recusas.Should().ContainSingle().Which;
        recusa.Field.Should().Be("etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].codigoDoDado");
        recusa.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FormularioNaMesmaFase_RespeitaAlcance(bool obrigatorio)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(false, Item("item", "dado"));
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases[0];
        FormularioDeclarado formulario = obrigatorio ? ColetaDeTeste.Obrigatorio("FORMULARIO", fase) : ColetaDeTeste.Facultativo("FORMULARIO", fase);
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(formulario, "dado")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        IReadOnlyList<FieldError> recusas = ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" });
        if (obrigatorio) recusas.Should().BeEmpty();
        else recusas.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    [Theory]
    [InlineData(1, false, false, false, false)]
    [InlineData(3, false, false, true, false)]
    [InlineData(3, false, false, true, true)]
    [InlineData(2, true, false, true, false)]
    [InlineData(3, false, true, false, false)]
    public void EtapaProdutora_RespeitaOrdem(int ordemProdutora, bool mesmaEtapa, bool faseAnterior, bool recusada, bool derivado)
    {
        (ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado) = CenarioDeOrdem(ordemProdutora, mesmaEtapa, faseAnterior);
        CatalogoDosDadosCitados catalogo = derivado ? CatalogoDosDadosCitados.Vazio with
        { DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { ["dado"] = ["dependencia"] } } : CatalogoDosDadosCitados.Vazio;
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(declarado, derivado ? "dependencia" : "dado", "outro")], catalogo, configuracao.Cronograma.CronogramaFases);
        IReadOnlyList<FieldError> recusas = ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado", "outro" });
        if (!recusada)
        {
            recusas.Should().BeEmpty();
            return;
        }

        ConferirRecusaDaEtapa(recusas);
    }

    [Fact]
    public void EtapaProdutoraPosterior_AcumulaRecusasNoMesmoItem()
    {
        (ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado) = CenarioDeOrdem(3, false, false);
        configuracao = configuracao.ComConferenciasDasBancas(null, new([new(Chave, null, [Item("item", "dado", "outro")])]));
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(declarado, "dado", "outro")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        IReadOnlyList<FieldError> recusas = ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado", "outro" });
        recusas.Select(static recusa => recusa.Origem).Should().Equal("dado", "outro");
        recusas.Select(static recusa => recusa.Field).Should().Equal(
            "etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].codigoDoDado",
            "etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][1].codigoDoDado");
        recusas.Select(static recusa => recusa.Error.Code).Should().Equal(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado, DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    private static (ConfiguracaoDeclarada Configuracao, FormularioDeclarado Formulario) CenarioDeOrdem(int ordemProdutora, bool mesmaEtapa, bool faseAnterior)
    {
        FaseCronograma anterior = (new ModeloDeFase("INSCRICAO", 1) { ColetaInscricao = true }).Adotada();
        FaseCronograma fase = new ModeloDeFase("HABILITACAO", 2).Adotada();
        EtapaProcesso banca = EtapaComChave("banca_etapa", "HABILITACAO", 2, true);
        EtapaProcesso produtora = mesmaEtapa ? banca : EtapaComChave("produtora", faseAnterior ? "INSCRICAO" : "HABILITACAO", ordemProdutora, false);
        ConfiguracaoDeclarada anteriorConfiguracao = DeclaracoesAdotadasDeTeste.Lida([anterior, fase], mesmaEtapa ? [banca] : [banca, produtora], OrigemNoDocumento.Identidade);
        FormularioDeclarado declarado = ColetaDeTeste.Obrigatorio("FORMULARIO", faseAnterior ? anterior : fase);
        FormularioProcesso formulario = FormularioProcesso.Proposto(declarado, []);
        formulario.DeclararEtapaProdutora(produtora.Chave.Valor);
        ConfiguracaoDeclarada configuracao = ComFormularioECondicao(anteriorConfiguracao, formulario)
            .ComConferenciasDasBancas(null, new([new(Chave, null, [Item("primeiro", "dado"), Item("segundo", "outro")])]));
        return (configuracao, declarado);
    }

    private static void ConferirRecusaDaEtapa(IReadOnlyList<FieldError> recusas)
    {
        recusas.Select(static recusa => recusa.Origem).Should().Equal("dado", "outro");
        recusas.Select(static recusa => recusa.Field).Should().Equal(
            "etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].codigoDoDado",
            "etapas[0].bancas[0].itensDeConferencia[1].condicoes[0][0].codigoDoDado");
        recusas.Select(static recusa => recusa.Error.Code).Should().Equal(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado, DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    private static EtapaProcesso EtapaComChave(string chave, string fase, int ordem, bool temBanca)
    {
        ModeloDeEtapa modelo = EtapaNaFase(fase) with { Ordem = ordem, Bancas = temBanca ? [BancaDaEtapa.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental))] : [] };
        return EtapaProcesso.Adotar(ChaveLocal.Criar(chave).Value, modelo.Identificacao(), modelo.Avaliacao(), [], new(null, null), new([], [], null), modelo.Bancas);
    }

    [Theory]
    [InlineData(true, false, false, 2, false)]
    [InlineData(true, false, false, 3, false)]
    [InlineData(true, false, true, 2, false)]
    [InlineData(false, false, false, 2, true)]
    [InlineData(true, true, false, 3, true)]
    public void PreAnalise_OrdemConsideraSomenteFormularioVinculado(bool preAnalise, bool outro, bool faseProdutora, int ordem, bool recusa)
    {
        (ConfiguracaoDeclarada configuracao, FormularioDeclarado formulario) = CenarioDaPreAnalise(preAnalise, outro, faseProdutora, ordem);
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(formulario, "dado")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        IReadOnlyList<FieldError> recusas = ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" });
        if (!recusa)
        {
            recusas.Should().BeEmpty();
            return;
        }

        recusas.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].codigoDoDado", DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado));
    }

    [Fact]
    public void PreAnalise_DependenciaDeOutroFormularioPosterior_Recusa()
    {
        (ConfiguracaoDeclarada configuracao, FormularioDeclarado vinculado) = CenarioDaPreAnalise(true, false, false, 2);
        FormularioDeclarado outro = configuracao.Coleta.Formularios.Single(f => f.Codigo.Valor == "OUTRO").Declarado;
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with
        { DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { ["dado"] = ["dependencia"] } };
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(vinculado, "dado"), ColetaDeTeste.Coleta(outro, "dependencia")], catalogo, configuracao.Cronograma.CronogramaFases);
        IReadOnlyList<FieldError> recusas = ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" });
        recusas.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].codigoDoDado", DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado));
    }

    private static (ConfiguracaoDeclarada, FormularioDeclarado) CenarioDaPreAnalise(bool preAnalise, bool outro, bool faseProdutora, int ordem)
    {
        FaseCronograma fase = (new ModeloDeFase("INSCRICAO", 1) { ColetaInscricao = true }).Adotada();
        EtapaProcesso banca = BancaDaPreAnalise(fase, preAnalise, faseProdutora);
        EtapaProcesso produtora = EtapaComChave("produtora", fase.Codigo, ordem, false);
        EtapaProcesso posterior = EtapaComChave("outra", fase.Codigo, 3, false);
        EtapaProcesso analise = ApoioDosVinculosDePreAnalise.Analise("analise", 4, preAnalise ? banca.Chave.Valor : null);
        ConfiguracaoDeclarada anterior = DeclaracoesAdotadasDeTeste.Lida([fase], [banca, produtora, posterior, analise], OrigemNoDocumento.Identidade);
        FormularioProcesso vinculado = FormularioDaEtapa("VINCULADO", fase, produtora);
        FormularioProcesso diferente = FormularioDaEtapa("OUTRO", fase, posterior);
        ColetaDeclarada coleta = new([], [], faseProdutora ? [vinculado] : [vinculado, diferente], [], [], [], null);
        ConfiguracaoDeclarada configuracao = new(anterior.Identidade, anterior.Cronograma, anterior.Avaliacao, anterior.Vagas, anterior.Exigencias, coleta, anterior.DivulgacaoETaxa);
        return (configuracao.ComConferenciasDasBancas(null, new([new(Chave, null, [Item("item", "dado")])])), outro ? diferente.Declarado : vinculado.Declarado);
    }

    private static EtapaProcesso BancaDaPreAnalise(FaseCronograma fase, bool preAnalise, bool faseProdutora)
    {
        ModeloDeEtapa modelo = EtapaNaFase(fase.Codigo) with
        {
            Ordem = 2,
            Carater = CaraterEtapa.Conferencia,
            Bancas = [BancaDaEtapa.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental))]
        };
        VinculosDaPreAnalise vinculos = new(preAnalise && faseProdutora ? fase.Chave.Valor : null, preAnalise && !faseProdutora ? "produtora" : null, null);
        return EtapaProcesso.Adotar(ChaveLocal.Criar("conferencia").Value, modelo.Identificacao() with { PreAnalise = vinculos }, modelo.Avaliacao(), [], new(null, null), new([], [], null), modelo.Bancas);
    }

    private static FormularioProcesso FormularioDaEtapa(string codigo, FaseCronograma fase, EtapaProcesso etapa)
    {
        FormularioDeclarado declarado = codigo == "VINCULADO" ? ColetaDeTeste.Facultativo(codigo, fase) : ColetaDeTeste.Obrigatorio(codigo, fase);
        FormularioProcesso formulario = FormularioProcesso.Proposto(declarado, []);
        formulario.DeclararEtapaProdutora(etapa.Chave.Valor);
        return formulario;
    }

    [Fact]
    public void BancaDeFase_NaoConsideraOrdemDaEtapaProdutora()
    {
        ConfiguracaoDeclarada anterior = Configuracao(false, Item("item", "dado"));
        FaseCronograma fase = anterior.Cronograma.CronogramaFases[0];
        EtapaProcesso produtora = EtapaComChave("produtora", fase.Codigo, 2, false);
        ConfiguracaoDeclarada comEtapa = DeclaracoesAdotadasDeTeste.Lida(anterior.Cronograma.CronogramaFases, [produtora], OrigemNoDocumento.Identidade);
        FormularioDeclarado declarado = ColetaDeTeste.Obrigatorio("FORMULARIO", fase);
        FormularioProcesso formulario = FormularioProcesso.Proposto(declarado, []);
        formulario.DeclararEtapaProdutora(produtora.Chave.Valor);
        ColetaDeclarada coleta = new([], [], [formulario], [], [], [], null);
        ConfiguracaoDeclarada configuracao = new(comEtapa.Identidade, comEtapa.Cronograma, comEtapa.Avaliacao, comEtapa.Vagas, comEtapa.Exigencias, coleta, comEtapa.DivulgacaoETaxa);
        configuracao = configuracao.ComConferenciasDasBancas(new([new(Chave, null, [Item("item", "dado")])]), null);
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(declarado, "dado")], CatalogoDosDadosCitados.Vazio, configuracao.Cronograma.CronogramaFases);
        ConferenciaDasCondicoesDosItensDasBancas.Conferir(configuracao, conhecimento, new HashSet<string> { "dado" }).Should().BeEmpty();
    }

}
