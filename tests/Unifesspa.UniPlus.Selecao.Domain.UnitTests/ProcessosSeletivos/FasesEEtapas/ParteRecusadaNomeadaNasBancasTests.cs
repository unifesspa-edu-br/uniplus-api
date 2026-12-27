namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNasBancasTests
{
    private static readonly CorretoresDasEtapas NenhumLido = new(new Dictionary<ReferenciaRegra, CorretoresDaRegra>());

    [Theory]
    [InlineData("cronograma_quem_avaliou_com_impedimento")]
    [InlineData("cronograma_quem_avaliou_com_outra_banca")]
    public void Item_ComRecursoRecusadoEBancasLegiveis_ContinuaDeterminado(string codigo)
    {
        ApoioDaSegundaInstancia.Cenario cenario = ApoioDaSegundaInstancia.Montar([ApoioDaSegundaInstancia.FaseQueAdmite()], [], "fases[0].regraRecurso");
        ItemConformidade item = ConferenciaDasBancas.Itens(null, cenario.Cronograma, cenario.Etapas, NenhumLido)
            .Single(item => item.Codigo == codigo);
        item.Ok.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, "cronograma_homologacao_das_inscricoes_com_banca")]
    [InlineData(null, "cronograma_importacao_externa_com_banca_de_importacao_de_candidatos")]
    [InlineData(OrigemCandidatos.ImportacaoExterna, "cronograma_importacao_externa_com_banca_de_importacao_de_candidatos")]
    public void Item_SemParteRecusada_NaoNomeiaDeclaracao(OrigemCandidatos? origem, string codigo)
    {
        ItemConformidade item = ConferenciaDasBancas.Itens(origem, CronogramaDoProcesso.Do([]), EtapasDoProcesso.Das([]), NenhumLido)
            .Single(item => item.Codigo == codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Item_InscricaoPropriaSemHomologacao_Atendido()
    {
        ItemConformidade item = ConferenciaDasBancas.Itens(OrigemCandidatos.InscricaoPropria,
            CronogramaDoProcesso.Do([]), EtapasDoProcesso.Das([]), NenhumLido)
            .Single(static item => item.Codigo == "cronograma_homologacao_das_inscricoes_com_banca");

        item.Ok.Should().BeTrue();
    }

    [Theory]
    [InlineData("cronograma_recurso_com_banca_que_julga")]
    [InlineData("cronograma_instancia_superior_admitida_pelo_tipo_de_banca")]
    [InlineData("cronograma_tipo_de_banca_com_o_minimo_de_bancas")]
    [InlineData("cronograma_banca_com_regra_de_deliberacao")]
    [InlineData("cronograma_banca_com_o_minimo_de_integrantes")]
    public void Item_ComBancaDaFaseRecusada_NomeiaFase(string codigo)
    {
        FaseCronograma fase = new ModeloDeFase("codigo-sentinela", 1) { Nome = "Avaliação" }.Adotada();
        EtapaProcesso etapa = new ModeloDeEtapa("Redação") { FaseCodigo = "codigo-sentinela" }.Adotada();
        OrigemNoDocumento origem = ComPartesRecusadas("fases[0].bancasRequeridas");
        ItemConformidade item = ConferenciaDasBancas.Itens(null, CronogramaDoProcesso.Do([fase], origem),
            EtapasDoProcesso.Das([etapa], origem), NenhumLido).Single(item => item.Codigo == codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\")");
        item.Mensagem.Should().NotContain("codigo-sentinela");
    }

    [Theory]
    [InlineData("cronograma_recurso_com_banca_que_julga")]
    [InlineData("cronograma_instancia_superior_admitida_pelo_tipo_de_banca")]
    [InlineData("cronograma_tipo_de_banca_com_o_minimo_de_bancas")]
    [InlineData("cronograma_banca_com_regra_de_deliberacao")]
    [InlineData("cronograma_banca_com_o_minimo_de_integrantes")]
    public void Item_ComBancaDaEtapaRecusada_NomeiaEtapa(string codigo)
    {
        EtapaProcesso etapa = new ModeloDeEtapa("Redação").Adotada();
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([etapa], ComPartesRecusadas("etapas[0].bancas"));
        ItemConformidade item = ConferenciaDasBancas.Itens(null, CronogramaDoProcesso.Do([]), etapas, NenhumLido)
            .Single(item => item.Codigo == codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Redação\")");
    }

    [Fact]
    public void Item_ComListaDeFasesRecusada_NomeiaLista()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("fases", null, null, Causa("fases"))]);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([], origem);
        ItemConformidade item = ConferenciaDasBancas.Itens(null, cronograma, EtapasDoProcesso.Das([]), NenhumLido)
            .Single(static item => item.Codigo == "cronograma_recurso_com_banca_que_julga");

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: lista de fases do documento)");
    }

    [Fact]
    public void Item_ComTipoDeFaseInexistente_NomeiaPosicaoSemCodigoOuChave()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "chave-sentinela", "TIPO-SENTINELA")));
        ItemConformidade item = ConferenciaDasBancas.Itens(null, Cronograma(lidos), EtapasDoProcesso.Das([]), NenhumLido)
            .Single(static item => item.Codigo == "cronograma_recurso_com_banca_que_julga");

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)");
        item.Mensagem.Should().NotContain("TIPO-SENTINELA").And.NotContain("chave-sentinela");
    }
}
