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

using static ApoioDasBancasDoProcesso;

/// <summary>Cada banca da lista das que publicam é conferida pela mesma recusa da banca responsável.</summary>
public sealed class BancasQuePublicamConferidasTests
{
    private static ProcessoSeletivo ProcessoComLista(string? responsavel, params string[] lista)
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]).IsSuccess.Should().BeTrue();
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar, responsavel);
        produto.DefinirBancasQuePublicam([.. lista.Select(chave => ChaveLocal.Criar(chave).Value)]);
        etapa.DefinirProdutos([produto]).IsSuccess.Should().BeTrue();
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes))]);
        BancaRequerida outra = BancaRequerida.Criar(ChaveLocal.Criar("outra").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        return ProcessoComEtapas([outra], etapa);
    }

    [Fact]
    public void Conferir_ListaValida_NaoRecusa()
    {
        BancaDaPublicacaoPrevista.Conferir(ProcessoComLista("banca", "banca").Declaracao()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ResponsavelEDepoisCadaPosicao_AcumulaNaOrdemComACausaDeCadaChave()
    {
        ProcessoSeletivo processo = ProcessoComLista("outra", "banca", "inexistente", "outra");

        IReadOnlyList<FieldError> recusas = BancaDaPublicacaoPrevista.Conferir(processo.Declaracao());

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("etapas[0].produtos[0].bancaResponsavelChave", "publicacao_prevista.banca_fora_do_contexto"),
            ("etapas[0].produtos[0].bancasQuePublicamChaves[1]", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("etapas[0].produtos[0].bancasQuePublicamChaves[2]", "publicacao_prevista.banca_fora_do_contexto"));
    }

    [Fact]
    public void Conferir_ListaVazia_NaoRecusa()
    {
        BancaDaPublicacaoPrevista.Conferir(ProcessoComLista(null).Declaracao()).Should().BeEmpty();
    }
}
