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

public sealed class BancaDaFaseNaPublicacaoDaEtapaTests
{
    [Theory]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar, false)]
    [InlineData(null, true)]
    public void Conferir_BancaDaFaseNaEtapa_ExigePapelNaPublicacao(PapelDaPublicacaoPrevista? papel, bool recusada)
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]);
        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_PROVA", papel, "banca_fase")]);
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca_fase").Value,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes), []);
        ProcessoSeletivo processo = ProcessoComEtapas([banca], etapa);

        IReadOnlyList<FieldError> recusas = BancaDaPublicacaoPrevista.Conferir(processo.Declaracao());

        if (recusada) recusas.Should().ContainSingle().Which.Error.Code.Should().Be("publicacao_prevista.banca_fora_do_contexto");
        else recusas.Should().BeEmpty();
    }
}
