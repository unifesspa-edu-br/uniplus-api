namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class BancasResponsaveisDosProdutosAplicadasTests
{
    [Theory]
    [InlineData(false, "nova")]
    [InlineData(true, "nova")]
    [InlineData(false, "inexistente")]
    [InlineData(true, "inexistente")]
    [InlineData(false, null)]
    [InlineData(true, null)]
    public void AplicarDocumentoDaRetificacao_BancaDoProdutoAlterada_PreservaProdutosEListas(bool naEtapa, string? chave)
    {
        ProcessoSeletivo processo = PrepararProcesso(naEtapa);
        IProdutoPublicado[] produtos = Produtos(processo, naEtapa);
        IProdutoPublicado produto = produtos.Single(item => item.AtoCodigo == "RESULTADO_TESTE" && item.Papel == PapelDaPublicacaoPrevista.Preliminar);
        Guid identidade = produto.Id;
        IProdutoPublicado outro = produtos.Single(item => item.AtoCodigo == "RESULTADO_TESTE" && item.Papel == PapelDaPublicacaoPrevista.Definitivo);
        ChaveLocal[] publicadoras = [.. produto.ChavesDasBancasQuePublicam];
        Aplicar(processo, new([new(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, ChaveDoLugar(processo, naEtapa), produto.AtoCodigo, produto.Papel, chave)]));
        Produtos(processo, naEtapa).Should().Equal(produtos);
        produto.Id.Should().Be(identidade);
        produto.BancaResponsavelChave.Should().Be(chave);
        IdentidadeDaBanca(produto).Should().Be(chave == "nova" ? processo.IdentidadesDasBancas.Single(banca => banca.Chave.Valor == chave).Id : null);
        produto.ChavesDasBancasQuePublicam.Should().Equal(publicadoras);
        outro.BancaResponsavelChave.Should().Be("anterior");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AplicarDocumentoDaRetificacao_SemBancasResponsaveis_PreservaProduto(bool naEtapa)
    {
        ProcessoSeletivo processo = PrepararProcesso(naEtapa);
        IProdutoPublicado produto = Produtos(processo, naEtapa).Single(item => item.AtoCodigo == "RESULTADO_TESTE" && item.Papel == PapelDaPublicacaoPrevista.Preliminar);
        Aplicar(processo, null);
        produto.BancaResponsavelChave.Should().Be("anterior");
        IdentidadeDaBanca(produto).Should().Be(processo.IdentidadesDasBancas.Single(banca => banca.Chave.Valor == "anterior").Id);
    }

    private static ProcessoSeletivo PrepararProcesso(bool naEtapa)
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        if (naEtapa) PrepararEtapa(processo);
        else PrepararFase(processo);
        Aplicar(processo, null);
        return processo;
    }

    private static void PrepararFase(ProcessoSeletivo processo)
    {
        FaseCronograma fase = processo.CronogramaFases[0];
        fase.IncluirBancas([BancaRequerida.Criar(Chave("anterior"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [], BancasDeTeste.Regra()),
            BancaRequerida.Criar(Chave("nova"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [], BancasDeTeste.Regra())]);
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO_TESTE", PapelDaPublicacaoPrevista.Preliminar, "anterior");
        produto.DefinirBancasQuePublicam([Chave("anterior")]);
        fase.AtualizarDe(fase, [.. fase.Produtos, produto, ProdutoDaFase.Criar("RESULTADO_TESTE", PapelDaPublicacaoPrevista.Definitivo, "anterior")]);
    }

    private static void PrepararEtapa(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas[0];
        etapa.IncluirBancas([BancaDaEtapa.Criar(Chave("anterior"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), BancasDeTeste.Regra()),
            BancaDaEtapa.Criar(Chave("nova"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra())]);
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO_TESTE", PapelDaPublicacaoPrevista.Preliminar, "anterior");
        produto.DefinirBancasQuePublicam([Chave("anterior")]);
        etapa.DefinirProdutos([.. etapa.Produtos, produto, ProdutoDaEtapa.Criar("RESULTADO_TESTE", PapelDaPublicacaoPrevista.Definitivo, "anterior")]).IsSuccess.Should().BeTrue();
    }

    private static IProdutoPublicado[] Produtos(ProcessoSeletivo processo, bool naEtapa) => naEtapa
        ? [.. processo.Etapas[0].Produtos.Cast<IProdutoPublicado>()]
        : [.. processo.CronogramaFases[0].Produtos.Cast<IProdutoPublicado>()];

    private static Guid? IdentidadeDaBanca(IProdutoPublicado produto) => produto switch
    {
        ProdutoDaFase fase => fase.BancaResponsavelId,
        ProdutoDaEtapa etapa => etapa.BancaResponsavelId,
        _ => throw new InvalidOperationException(),
    };

    private static string ChaveDoLugar(ProcessoSeletivo processo, bool naEtapa) =>
        naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor;

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value;

    private static void Aplicar(ProcessoSeletivo processo, BancasResponsaveisDosProdutosLidas? bancas) =>
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null) { BancasResponsaveisDosProdutos = bancas }).IsSuccess.Should().BeTrue();
}
