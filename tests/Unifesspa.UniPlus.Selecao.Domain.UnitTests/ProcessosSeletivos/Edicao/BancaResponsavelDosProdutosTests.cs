namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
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

public sealed class BancaResponsavelDosProdutosTests
{
    private const string AtoDaFase = "COMUNICADO_DA_FASE";
    private const string AtoDaEtapa = "COMUNICADO_DA_ETAPA";

    private static readonly Guid OrigemDaFase = Guid.CreateVersion7();

    private static BancaRequerida BancaDaFase() => BancasDeTeste.DaHomologacaoDasInscricoesDaFase();

    private static FaseCronograma Fase(BancaRequerida? banca, string? citada) =>
        new ModeloDeFase("AVALIACAO", 1) { OrigemId = OrigemDaFase, Bancas = banca is null ? [] : [banca], Produtos = [ProdutoDaFase.Criar(AtoDaFase, null, citada)] }.Criar();

    private static EtapaProcesso Etapa(string? citada) =>
        new ModeloDeEtapa("Prova") { FaseCodigo = "AVALIACAO", Produtos = [ProdutoDaEtapa.Criar(AtoDaEtapa, null, citada)] }.Criar();

    private static ProdutoDaFase ProdutoDaFaseDe(ProcessoSeletivo processo) => processo.CronogramaFases.Single().Produtos.Single();

    private static ProdutoDaEtapa ProdutoDaEtapaDe(ProcessoSeletivo processo) => processo.Etapas.Single().Produtos.Single();

    private static Guid IdDaBancaDaFase(ProcessoSeletivo processo) => processo.CronogramaFases.Single().BancasRequeridas.Single().Id;

    [Fact]
    public void DefinirCronogramaFases_ChaveDeBancaDaFase_GravaAIdentidadeDaBanca()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();

        processo.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        ProdutoDaFase produto = ProdutoDaFaseDe(processo);
        produto.BancaResponsavelChave.Should().Be(banca.Chave.Valor);
        produto.BancaResponsavelId.Should().Be(IdDaBancaDaFase(processo));
    }

    [Fact]
    public void DefinirCronogramaFases_ChaveSemBanca_MantemAChaveSemIdentidade()
    {
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();

        processo.DefinirCronogramaFases([Fase(BancaDaFase(), "banca-inexistente")], [], new([])).IsSuccess.Should().BeTrue();

        ProdutoDaFaseDe(processo).BancaResponsavelChave.Should().Be("banca-inexistente");
        ProdutoDaFaseDe(processo).BancaResponsavelId.Should().BeNull();
    }

    [Fact]
    public void DefinirEtapas_ChaveDeBancaDaFase_GravaAIdentidadeDaBanca()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, null)], [], new([])).IsSuccess.Should().BeTrue();

        processo.DefinirEtapas([Etapa(banca.Chave.Valor)], new([])).IsSuccess.Should().BeTrue();

        ProdutoDaEtapaDe(processo).BancaResponsavelId.Should().Be(IdDaBancaDaFase(processo));
    }

    [Fact]
    public void DefinirCronogramaFases_EtapaGravadaAntesComChaveDaFaseNova_ResolveNaOutraOrdem()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo etapaDepois = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        etapaDepois.DefinirCronogramaFases([Fase(banca, null)], [], new([])).IsSuccess.Should().BeTrue();
        etapaDepois.DefinirEtapas([Etapa(banca.Chave.Valor)], new([])).IsSuccess.Should().BeTrue();

        ProcessoSeletivo etapaAntes = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        etapaAntes.DefinirCronogramaFases([Fase(null, null)], [], new([])).IsSuccess.Should().BeTrue();
        etapaAntes.DefinirEtapas([Etapa(banca.Chave.Valor)], new([])).IsSuccess.Should().BeTrue();
        etapaAntes.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        ProdutoDaEtapaDe(etapaDepois).BancaResponsavelId.Should().Be(IdDaBancaDaFase(etapaDepois));
        ProdutoDaEtapaDe(etapaAntes).BancaResponsavelId.Should().Be(IdDaBancaDaFase(etapaAntes));
        ProdutoDaFaseDe(etapaAntes).BancaResponsavelId.Should().Be(IdDaBancaDaFase(etapaAntes));
    }

    [Fact]
    public void NascerDoDocumentoDoRascunho_ChaveDeBanca_GravaAIdentidadeDaBanca()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo original = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        original.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), original.UnidadeAdministradoraOrigemId, original.Declaracao());

        ProdutoDaFaseDe(processo).BancaResponsavelId.Should().Be(IdDaBancaDaFase(processo));
    }

    [Fact]
    public void DefinirCronogramaFases_BancaRetirada_ZeraAIdentidadeEMantemAChave()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        processo.DefinirCronogramaFases([Fase(null, banca.Chave.Valor)], [], new([]))
            .IsSuccess.Should().BeTrue();

        ProdutoDaFaseDe(processo).BancaResponsavelChave.Should().Be(banca.Chave.Valor);
        ProdutoDaFaseDe(processo).BancaResponsavelId.Should().BeNull();
        processo.IdentidadesDasBancas.Should().BeEmpty();
    }

    [Fact]
    public void DefinirCronogramaFases_BancaRecriadaComAMesmaChave_RecebeAIdentidadeNova()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();
        Guid antiga = IdDaBancaDaFase(processo);

        BancaRequerida recriada = BancaDaFase();
        processo.DefinirCronogramaFases([Fase(recriada, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        Guid atual = IdDaBancaDaFase(processo);
        ProdutoDaFaseDe(processo).BancaResponsavelId.Should().Be(atual);
        processo.IdentidadesDasBancas.Should().ContainSingle(identidade => identidade.Id == atual);
        atual.Should().NotBe(antiga);
    }

    [Fact]
    public void DefinirCronogramaFases_EditarAChave_ZeraAIdentidadeAntesDeResolver()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        processo.DefinirCronogramaFases([Fase(banca, "outra-banca")], [], new([])).IsSuccess.Should().BeTrue();

        ProdutoDaFaseDe(processo).BancaResponsavelChave.Should().Be("outra-banca");
        ProdutoDaFaseDe(processo).BancaResponsavelId.Should().BeNull();
    }

    [Fact]
    public void AtualizarBanca_ChaveDiferente_ZeraAIdentidadeEChaveIgualMantem()
    {
        BancaRequerida banca = BancaDaFase();
        ProdutoDaFase produto = ProdutoDaFase.Criar(AtoDaFase, null, banca.Chave.Valor);
        produto.ResolverBancas(new([IdentidadesDasBancasDeTeste.Da(banca)]));
        produto.BancaResponsavelId.Should().Be(banca.Id);

        ((IProdutoPublicado)produto).AtualizarBanca(banca.Chave.Valor);
        produto.BancaResponsavelId.Should().Be(banca.Id);

        ((IProdutoPublicado)produto).AtualizarBanca("outra");
        produto.BancaResponsavelChave.Should().Be("outra");
        produto.BancaResponsavelId.Should().BeNull();
    }

    [Fact]
    public void RecopiarAoCongelar_MantemAIdentidadeResolvida()
    {
        BancaRequerida banca = BancaDaFase();
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase(banca, banca.Chave.Valor)], [], new([])).IsSuccess.Should().BeTrue();

        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(),
            new ProtecaoVigenteDasExigencias(new Dictionary<string, ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()),
            MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>())).IsSuccess.Should().BeTrue();

        ProdutoDaFaseDe(processo).BancaResponsavelId.Should().Be(IdDaBancaDaFase(processo));
    }

    [Fact]
    public void BancasDoProcessoPorChave_ChaveExataOuNula()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaFase());
        BancasDoProcessoPorChave bancas = new([identidade]);

        bancas.IdDa(identidade.Chave.Valor).Should().Be(identidade.Id);
        bancas.IdDa(identidade.Chave.Valor.ToUpperInvariant()).Should().BeNull();
        bancas.IdDa(null).Should().BeNull();
    }
}
