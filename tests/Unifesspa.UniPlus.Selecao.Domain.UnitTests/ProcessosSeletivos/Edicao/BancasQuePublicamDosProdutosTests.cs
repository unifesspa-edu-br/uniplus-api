namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A lista das bancas que publicam cada publicação prevista: chave declarada, identidade derivada e posição.</summary>
public sealed class BancasQuePublicamDosProdutosTests
{
    private const string AtoDaFase = "COMUNICADO_DA_FASE";
    private const string OutroAtoDaFase = "OUTRO_COMUNICADO_DA_FASE";
    private const string AtoDaEtapa = "COMUNICADO_DA_ETAPA";

    private static readonly Guid OrigemDaFase = Guid.CreateVersion7();

    private static BancaRequerida Banca() => BancasDeTeste.DaHomologacaoDasInscricoesDaFase();

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value;

    private static ProdutoDaFase ProdutoDaFaseCom(string ato, params string[] chaves)
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar(ato, null);
        produto.DefinirBancasQuePublicam([.. chaves.Select(Chave)]);
        return produto;
    }

    private static FaseCronograma Fase(BancaRequerida? banca, params ProdutoDaFase[] produtos) =>
        new ModeloDeFase("AVALIACAO", 1) { OrigemId = OrigemDaFase, Bancas = banca is null ? [] : [banca], Produtos = produtos }.Criar();

    private static EtapaProcesso Etapa(params string[] chaves)
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar(AtoDaEtapa, null);
        produto.DefinirBancasQuePublicam([.. chaves.Select(Chave)]);
        return new ModeloDeEtapa("Prova") { FaseCodigo = "AVALIACAO", Produtos = [produto] }.Criar();
    }

    private static ProdutoDaFase[] ProdutosDaFase(ProcessoSeletivo processo) => processo.CronogramaFases.Single().Produtos.ToArray();

    private static Guid IdDaBanca(ProcessoSeletivo processo) => processo.CronogramaFases.Single().BancasRequeridas.Single().Id;

    [Fact]
    public void DefinirCronogramaFases_ListaComBancaDaFase_GravaIdentidadeChaveEPosicao()
    {
        BancaRequerida banca = Banca();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();

        processo.DefinirCronogramaFases([Fase(banca, ProdutoDaFaseCom(AtoDaFase, "sem_banca", banca.Chave.Valor))], [], new([])).IsSuccess.Should().BeTrue();

        IReadOnlyList<BancaDaPublicacaoDaFase> lista = ProdutosDaFase(processo).Single().BancasQuePublicam;
        lista.Select(static linha => (linha.Chave.Valor, linha.Posicao)).Should().Equal(("sem_banca", 1), (banca.Chave.Valor, 2));
        lista[0].BancaId.Should().BeNull();
        lista[1].BancaId.Should().Be(IdDaBanca(processo));
        lista.Should().OnlyContain(linha => linha.PublicacaoPrevistaId == ProdutosDaFase(processo).Single().Id);
    }

    [Fact]
    public void DefinirEtapas_ListaComBancaDaFase_GravaIdentidade()
    {
        BancaRequerida banca = Banca();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca)], [], new([])).IsSuccess.Should().BeTrue();

        processo.DefinirEtapas([Etapa(banca.Chave.Valor)], new([])).IsSuccess.Should().BeTrue();

        processo.Etapas.Single().Produtos.Single().BancasQuePublicam.Single().BancaId.Should().Be(IdDaBanca(processo));
    }

    [Fact]
    public void NascerDoDocumentoDoRascunho_ListaComBanca_GravaIdentidade()
    {
        BancaRequerida banca = Banca();
        ProcessoSeletivo original = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        original.DefinirCronogramaFases([Fase(banca, ProdutoDaFaseCom(AtoDaFase, banca.Chave.Valor))], [], new([])).IsSuccess.Should().BeTrue();

        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), original.UnidadeAdministradoraOrigemId, original.Declaracao());

        ProdutosDaFase(processo).Single().BancasQuePublicam.Single().BancaId.Should().Be(IdDaBanca(processo));
    }

    [Fact]
    public void DefinirCronogramaFases_BancaRetirada_ZeraAIdentidadeEMantemAChave()
    {
        BancaRequerida banca = Banca();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, ProdutoDaFaseCom(AtoDaFase, banca.Chave.Valor))], [], new([])).IsSuccess.Should().BeTrue();

        processo.DefinirCronogramaFases([Fase(null, ProdutoDaFaseCom(AtoDaFase, banca.Chave.Valor))], [], new([])).IsSuccess.Should().BeTrue();

        BancaDaPublicacaoDaFase linha = ProdutosDaFase(processo).Single().BancasQuePublicam.Single();
        linha.Chave.Valor.Should().Be(banca.Chave.Valor);
        linha.BancaId.Should().BeNull();
        processo.IdentidadesDasBancas.Should().BeEmpty();
    }

    [Fact]
    public void DefinirCronogramaFases_MesmaBancaEmDoisProdutos_AmbosRecebemAIdentidade()
    {
        BancaRequerida banca = Banca();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();

        processo.DefinirCronogramaFases(
            [Fase(banca, ProdutoDaFaseCom(AtoDaFase, banca.Chave.Valor), ProdutoDaFaseCom(OutroAtoDaFase, banca.Chave.Valor))], [], new([])).IsSuccess.Should().BeTrue();

        ProdutosDaFase(processo).Should().HaveCount(2).And.OnlyContain(
            produto => produto.BancasQuePublicam.Single().BancaId == IdDaBanca(processo));
    }

    [Fact]
    public void DefinirCronogramaFases_ReordenarAListaMantemAsLinhasEPersisteSoAPosicao()
    {
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(null, ProdutoDaFaseCom(AtoDaFase, "a", "b", "c"))], [], new([])).IsSuccess.Should().BeTrue();
        ProdutoDaFase produto = ProdutosDaFase(processo).Single();
        BancaDaPublicacaoDaFase[] antes = [.. produto.BancasQuePublicam];

        processo.DefinirCronogramaFases([Fase(null, ProdutoDaFaseCom(AtoDaFase, "c", "a", "d"))], [], new([])).IsSuccess.Should().BeTrue();

        BancaDaPublicacaoDaFase[] depois = [.. ProdutosDaFase(processo).Single().BancasQuePublicam];
        ProdutosDaFase(processo).Single().Should().BeSameAs(produto);
        depois.Select(static linha => (linha.Chave.Valor, linha.Posicao)).Should().Equal(("c", 1), ("a", 2), ("d", 3));
        depois[0].Should().BeSameAs(antes[2]);
        depois[1].Should().BeSameAs(antes[0]);
        antes[1].Should().NotBeSameAs(depois[2]);
    }

    [Fact]
    public void DefinirBancasQuePublicam_ListaVaziaEOmitida_ValemOMesmo()
    {
        ProdutoDaFase produto = ProdutoDaFaseCom(AtoDaFase, "a");

        produto.DefinirBancasQuePublicam([]);

        produto.BancasQuePublicam.Should().BeEmpty();
        ProdutoDaFase.Criar(AtoDaFase, null).BancasQuePublicam.Should().BeEmpty();
        LeituraDasChavesDasBancasQuePublicam.Ler(null).Should().BeEquivalentTo(LeituraDasChavesDasBancasQuePublicam.Ler([]));
    }

    [Fact]
    public void ReconciliarProdutos_LinhaDoProdutoRastreadoRecebeAListaDoQueChegou()
    {
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(null, ProdutoDaFaseCom(AtoDaFase, "a", "b"))], [], new([])).IsSuccess.Should().BeTrue();
        ProdutoDaFase rastreado = ProdutosDaFase(processo).Single();

        processo.DefinirCronogramaFases([Fase(null, ProdutoDaFaseCom(AtoDaFase, "b", "a"))], [], new([])).IsSuccess.Should().BeTrue();

        ProdutosDaFase(processo).Single().Should().BeSameAs(rastreado);
        rastreado.BancasQuePublicam.Select(static linha => linha.Chave.Valor).Should().Equal("b", "a");
    }

    [Fact]
    public void RecopiarAoCongelar_MantemAIdentidadeDaLista()
    {
        BancaRequerida banca = Banca();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, ProdutoDaFaseCom(AtoDaFase, banca.Chave.Valor))], [], new([])).IsSuccess.Should().BeTrue();

        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(),
            new ProtecaoVigenteDasExigencias(new Dictionary<string, ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()),
            MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>())).IsSuccess.Should().BeTrue();

        ProdutosDaFase(processo).Single().BancasQuePublicam.Single().BancaId.Should().Be(IdDaBanca(processo));
    }

    [Fact]
    public void Ler_ChaveInvalidaERepetida_RecusaSoAChaveEMantemAsDemais()
    {
        ChavesDaListaLidas lidas = LeituraDasChavesDasBancasQuePublicam.Ler(["a", "Invalida", "b", "a", null]);

        lidas.Validas.Select(static chave => chave.Valor).Should().Equal("a", "b");
        lidas.Recusas.Select(static recusa => (recusa.Indice, recusa.Erro.Code)).Should().Equal(
            (1, "DocumentoDaConfiguracao.ValorInvalido"), (3, "DocumentoDaConfiguracao.ChaveRepetida"), (4, "DocumentoDaConfiguracao.ValorInvalido"));
    }

    [Fact]
    public void Criar_ArgumentosInvalidos_Recusa()
    {
        Guid publicacao = Guid.CreateVersion7();

        Action semPublicacao = () => BancaDaPublicacaoDaFase.Criar(Guid.Empty, Chave("a"), 1);
        Action semChave = () => BancaDaPublicacaoDaEtapa.Criar(publicacao, default, 1);
        Action posicaoZero = () => BancaDaPublicacaoDaEtapa.Criar(publicacao, Chave("a"), 0);

        semPublicacao.Should().Throw<ArgumentOutOfRangeException>();
        semChave.Should().Throw<ArgumentException>();
        posicaoZero.Should().Throw<ArgumentOutOfRangeException>();
    }
}
