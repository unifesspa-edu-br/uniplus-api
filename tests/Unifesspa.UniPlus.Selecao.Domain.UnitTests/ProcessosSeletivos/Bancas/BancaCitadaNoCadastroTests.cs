namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDasBancasDoProcesso;

/// <summary>
/// A banca que a publicação prevista cita e o processo não declara não recusa o cadastro pela importação, que guarda a chave
/// pendente; congelar recusa, e acumula a recusa com as outras na ordem da conferência.
/// </summary>
public sealed class BancaCitadaNoCadastroTests
{
    private const string ChaveInexistente = "DocumentoDaConfiguracao.ChaveInexistente";
    private const string ForaDoContexto = "publicacao_prevista.banca_fora_do_contexto";

    private static ProcessoSeletivo ProcessoComBancasCitadasSemDeclaracao()
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]);
        etapa.DefinirProdutos([
            ProdutoDaEtapa.Criar("RESULTADO_A", PapelDaPublicacaoPrevista.Preliminar, "outra"),
            ProdutoDaEtapa.Criar("RESULTADO_B", PapelDaPublicacaoPrevista.Preliminar, "inexistente"),
        ]);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes))]);
        BancaRequerida outra = BancaRequerida.Criar(ChaveLocal.Criar("outra").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        return ProcessoComEtapas([outra], etapa);
    }

    [Fact]
    public void ConferirOCadastro_BancaCitadaSemDeclaracao_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoComBancasCitadasSemDeclaracao();

        IEnumerable<string> codigos = ConferenciaDoCadastroDoProcesso
            .Conferir(processo.Declaracao(), new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal), new MotivosEscolhidos([], VersaoConfiguracao.NumeroDaAbertura))
            .Select(static causa => causa.Error.Code);

        codigos.Should().NotContain([ChaveInexistente, ForaDoContexto]);
    }

    [Fact]
    public void Congelar_BancaCitadaSemDeclaracao_RecusaAcumuladaNaSequenciaCompleta()
    {
        ProcessoSeletivo processo = ProcessoComBancasCitadasSemDeclaracao();

        string[] codigos = [.. CodigosDaConferencia(processo, Corretores())];

        codigos.Should().ContainInOrder(ForaDoContexto, ChaveInexistente, "Banca.RegraDeDeliberacaoObrigatoria");
    }
}
