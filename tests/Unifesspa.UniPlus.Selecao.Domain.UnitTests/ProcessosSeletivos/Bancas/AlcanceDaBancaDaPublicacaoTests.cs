namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static ApoioDasBancasDoProcesso;

public sealed class AlcanceDaBancaDaPublicacaoTests
{
    [Theory]
    [InlineData(false, "fase", null)]
    [InlineData(true, "propria", null)]
    [InlineData(true, "fase", "publicacao_prevista.banca_fora_do_contexto")]
    [InlineData(false, "outra", "publicacao_prevista.banca_fora_do_contexto")]
    [InlineData(false, "ausente", "DocumentoDaConfiguracao.ChaveInexistente")]
    public void Conferir_BancaDaEtapaOuDaFase_RespeitaCompetencia(bool propria, string chave, string? erro)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(chave, propria);
        IReadOnlyList<FieldError> causas = BancaDaPublicacaoPrevista.Conferir(configuracao);
        if (erro is null) causas.Should().BeEmpty();
        else causas.Should().ContainSingle().Which.Error.Code.Should().Be(erro);
    }

    [Fact]
    public void Conferir_RecusasIndependentesNasListas_AcumulaNaOrdemDeOrigem()
    {
        ConfiguracaoDeclarada configuracao = Configuracao("ausente", false, "outra");
        FieldError falha = new("/fases/0/bancasRequeridas/0/tipoBancaCodigo", new DomainError("tipo", "inválido"));
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new ParteRecusada("fases[0].bancasRequeridas", "recusada", 0, falha)]);
        IReadOnlyList<FieldError> causas = BancaDaPublicacaoPrevista.Conferir(configuracao.ComOrigem(origem));
        causas.Select(c => (c.Field, c.Error.Code, c.Error.Message)).Should().Equal(
            ("fases[0].produtos[0].bancaResponsavelChave", "publicacao_prevista.banca_fora_do_contexto", "Indique uma banca responsável pela matéria e alcançada pelo item previsto."),
            ("etapas[0].produtos[0].bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente", "O nome-chave 'ausente' não foi encontrado entre as bancas declaradas. Escolha uma banca declarada ou corrija o nome-chave."));
    }

    [Fact]
    public void Conferir_ProdutosEmOrdemDeOrigemDiferente_DevolveRecusasNaOrdemEnviada()
    {
        ConfiguracaoDeclarada configuracao = Configuracao("ausente", false);
        configuracao.Avaliacao.Etapas.Single().DefinirProdutos([
            ProdutoDaEtapa.Criar("RESULTADO_A", PapelDaPublicacaoPrevista.Preliminar, "outra"),
            ProdutoDaEtapa.Criar("RESULTADO_B", PapelDaPublicacaoPrevista.Preliminar, "ausente"),
        ]);
        OrigemNoDocumento origem = OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>> { ["etapas[0].produtos"] = [1, 0] });
        BancaDaPublicacaoPrevista.Conferir(configuracao.ComOrigem(origem)).Select(causa => causa.Error.Code).Should().Equal(
            "DocumentoDaConfiguracao.ChaveInexistente", "publicacao_prevista.banca_fora_do_contexto");
    }

    [Theory]
    [InlineData("fases", "fase-recusada")]
    [InlineData("etapas", "etapa-recusada")]
    [InlineData("fases[0].bancasRequeridas", "ausente")]
    public void Conferir_DestinoPodeEstarNaParteRecusada_NaoConcluiInexistencia(string caminho, string chave)
    {
        ConfiguracaoDeclarada configuracao = Configuracao("ausente", false);
        FieldError falha = new("campo", new DomainError("leitura", "inválido"));
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new ParteRecusada(caminho, chave, 0, falha)]);
        BancaDaPublicacaoPrevista.Conferir(configuracao.ComOrigem(origem)).Should().BeEmpty();
    }

    private static ConfiguracaoDeclarada Configuracao(string chave, bool propria, string? chaveDaFase = null)
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]);
        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar, chave)]);
        if (propria) etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("propria").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes))]);
        FaseCronograma fase = Fase(chaveDaFase);
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        return processo.Declaracao();
    }

    private static FaseCronograma Fase(string? chave) => new ModeloDeFase("RESULTADO_FINAL", 1)
    {
        AgrupaEtapas = true,
        TiposDeDecisao = ["NOTA_DA_ETAPA"],
        Bancas = [Banca("fase", TipoDeBanca.CorrecaoDeRedacoes), Banca("outra", TipoDeBanca.AnaliseDocumental)],
        Produtos = chave is null ? [] : [ProdutoDaFase.Criar("RESULTADO_FASE", PapelDaPublicacaoPrevista.Preliminar, chave)],
    }.Criar();

    private static BancaRequerida Banca(string chave, TipoDeBanca tipo) =>
        BancaRequerida.Criar(ChaveLocal.Criar(chave).Value, TiposDeBancaCopiadosDeTeste.De(tipo), []);
}
