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

public sealed class ReferenciasABancasRetiradasTests
{
    [Fact]
    public void Conferir_BancasRetiradasAindaCitadas_AcumulaTodasNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoComReferencias();
        processo.CronogramaFases.Single().RetirarBancas([ChaveLocal.Criar("banca_fase").Value]);
        processo.Etapas.Single().RetirarBancas([ChaveLocal.Criar("banca_etapa").Value]);
        IReadOnlyList<FieldError> recusas = BancaDaPublicacaoPrevista.Conferir(processo.Declaracao());
        recusas.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].produtos[0].bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("fases[0].produtos[0].bancasQuePublicamChaves[0]", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("etapas[0].produtos[0].bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("etapas[0].produtos[0].bancasQuePublicamChaves[0]", "DocumentoDaConfiguracao.ChaveInexistente"));
    }

    private static ProcessoSeletivo ProcessoComReferencias()
    {
        EtapaProcesso etapa = NovaEtapa("Prova", 1);
        etapa.DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, ChaveLocal.Criar("banca_etapa").Value)]);
        ProdutoDaEtapa produtoDaEtapa = ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar, "banca_etapa");
        produtoDaEtapa.DefinirBancasQuePublicam([ChaveLocal.Criar("banca_etapa").Value]);
        etapa.DefinirProdutos([produtoDaEtapa]).IsSuccess.Should().BeTrue();
        BancaRequerida banca = BancasDeTeste.DaFase(TipoDeBanca.Entrevista, ChaveLocal.Criar("banca_fase").Value);
        ProcessoSeletivo processo = ProcessoComEtapas([banca], etapa);
        ProdutoDaFase produtoDaFase = ProdutoDaFase.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar, "banca_fase");
        produtoDaFase.DefinirBancasQuePublicam([ChaveLocal.Criar("banca_fase").Value]);
        FaseCronograma fase = processo.CronogramaFases.Single();
        fase.AtualizarDe(fase, [produtoDaFase]);
        return processo;
    }
}
