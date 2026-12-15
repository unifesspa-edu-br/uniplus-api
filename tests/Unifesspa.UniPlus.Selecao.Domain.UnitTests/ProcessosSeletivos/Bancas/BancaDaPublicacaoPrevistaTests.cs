namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static ApoioDasBancasDoProcesso;

public sealed class BancaDaPublicacaoPrevistaTests
{
    [Theory]
    [InlineData("banca", null)]
    [InlineData(null, null)]
    [InlineData("inexistente", "DocumentoDaConfiguracao.ChaveInexistente")]
    [InlineData("outra", "publicacao_prevista.banca_fora_do_contexto")]
    public void Conferir_ChaveDaPublicacao_AcumulaRecusaQuandoNecessario(string? chave, string? codigo)
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]).IsSuccess.Should().BeTrue();
        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar, chave)]).IsSuccess.Should().BeTrue();
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes))]);
        BancaRequerida outra = BancaRequerida.Criar(ChaveLocal.Criar("outra").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        ProcessoSeletivo processo = ProcessoComEtapas([outra], etapa);

        IReadOnlyList<FieldError> recusas = BancaDaPublicacaoPrevista.Conferir(processo.Declaracao());

        if (codigo is null) recusas.Should().BeEmpty();
        else recusas.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
    }

    [Fact]
    public void Conferir_DuasPublicacoesERegraDeBancaAusente_AcumulaTodasAsCausas()
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]);
        etapa.DefinirProdutos([
            ProdutoDaEtapa.Criar("RESULTADO_A", PapelDaPublicacaoPrevista.Preliminar, "outra"),
            ProdutoDaEtapa.Criar("RESULTADO_B", PapelDaPublicacaoPrevista.Preliminar, "inexistente"),
        ]);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes))]);
        BancaRequerida outra = BancaRequerida.Criar(ChaveLocal.Criar("outra").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        ProcessoSeletivo processo = ProcessoComEtapas([outra], etapa);

        string[] codigos = [.. CodigosDaConferencia(processo, Corretores())];

        codigos.Should().ContainInOrder("publicacao_prevista.banca_fora_do_contexto", "DocumentoDaConfiguracao.ChaveInexistente", "Banca.RegraDeDeliberacaoObrigatoria");
    }

    [Fact]
    public void DefinirProdutos_OmissaoDaBanca_RetiraDeclaracaoPreservandoIdentidade()
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar, "banca")]);
        Guid id = etapa.Produtos.Single().Id;

        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar)]);

        etapa.Produtos.Single().Id.Should().Be(id);
        etapa.Produtos.Single().BancaResponsavelChave.Should().BeNull();
    }
}
