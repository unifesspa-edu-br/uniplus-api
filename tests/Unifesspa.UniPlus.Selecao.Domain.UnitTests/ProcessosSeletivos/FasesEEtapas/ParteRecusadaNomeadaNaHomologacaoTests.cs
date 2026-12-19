namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNaHomologacaoTests
{
    private const string Banca = "cronograma_homologacao_das_inscricoes_com_banca";
    private const string Importacao = "cronograma_importacao_externa_com_banca_de_importacao_de_candidatos";
    private const string Exigida = "cronograma_homologacao_das_inscricoes_exigida";
    private const string Ciclo = "cronograma_homologacao_das_inscricoes_com_ciclo_recursal";
    private const string Inep = "cronograma_homologacao_das_inscricoes_com_confirmacao_do_inep";
    private static readonly CorretoresDasEtapas NenhumLido = new(new Dictionary<ReferenciaRegra, CorretoresDaRegra>());

    [Theory]
    [InlineData(Banca)]
    [InlineData(Importacao)]
    [InlineData(Exigida)]
    [InlineData(Ciclo)]
    [InlineData(Inep)]
    public void Item_ComTipoDeFaseInexistente_NomeiaPosicaoSemSentinela(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "chave-sentinela", "TIPO-SENTINELA")));
        ItemConformidade item = Item(codigo, OrigemCandidatos.ImportacaoExterna, Cronograma(lidos), ComEnem());
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)");
        item.Mensagem.Should().NotContain("TIPO-SENTINELA").And.NotContain("chave-sentinela");
    }

    [Theory]
    [InlineData(Banca)]
    [InlineData(Importacao)]
    [InlineData(Exigida)]
    [InlineData(Ciclo)]
    [InlineData(Inep)]
    public void Item_ComListaDeFasesRecusada_NomeiaLista(string codigo)
    {
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("fases", null, null, Causa("fases"))]);
        ItemConformidade item = Item(codigo, OrigemCandidatos.ImportacaoExterna, CronogramaDoProcesso.Do([], origem), ComEnem());
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: lista de fases do documento)");
    }

    [Theory]
    [InlineData(Banca)]
    [InlineData(Importacao)]
    public void Item_ComBancasDaEtapaRecusadas_NomeiaEtapa(string codigo)
    {
        ModeloDeFase fase = new ModeloDeFase("HOMOLOGACAO", 1).Homologando(RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", []));
        ModeloDeEtapa etapa = new("Redação") { FaseCodigo = "HOMOLOGACAO" };
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([etapa.Adotada()], ComPartesRecusadas("etapas[0].bancas"));
        ItemConformidade item = Item(codigo, OrigemCandidatos.ImportacaoExterna, CronogramaDoProcesso.Do([fase.Adotada()]), etapas);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Redação\")");
    }

    [Theory]
    [InlineData(Banca, "bancasRequeridas")]
    [InlineData(Importacao, "bancasRequeridas")]
    [InlineData(Exigida, "regraDeHomologacao")]
    [InlineData(Ciclo, "produtos")]
    [InlineData(Inep, "regraDeHomologacao")]
    public void Item_ComParteDaFaseRecusada_NomeiaFase(string codigo, string parte)
    {
        ModeloDeFase fase = new ModeloDeFase("HOMOLOGACAO", 1).Homologando(RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", []));
        if (codigo == Ciclo)
            fase = fase.Publicando(ModeloDeFase.Preliminar("RESULTADO"), ModeloDeFase.Definitivo("RESULTADO"));
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase.Adotada()], ComPartesRecusadas($"fases[0].{parte}"));
        ItemConformidade item = Item(codigo, OrigemCandidatos.ImportacaoExterna, cronograma, ComEnem());
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Fase de avaliação\")");
    }

    [Theory]
    [InlineData(Inep)]
    public void Item_ComListaDeEtapasRecusada_NomeiaLista(string codigo)
    {
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("etapas", null, null, Causa("etapas"))]);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([], origem);
        ItemConformidade item = Item(codigo, OrigemCandidatos.InscricaoPropria, CronogramaDoProcesso.Do([]), etapas);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: lista de etapas do documento)");
    }

    [Theory]
    [InlineData(Banca)]
    [InlineData(Importacao)]
    [InlineData(Exigida)]
    [InlineData(Ciclo)]
    public void Item_OrigemNulaComFaseRecusada_NaoNomeiaParte(string codigo)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([], ComPartesRecusadas("fases"));
        ItemConformidade item = Item(codigo, null, cronograma, EtapasDoProcesso.Das([]));
        item.Ok.Should().BeFalse();
        if (codigo == Ciclo)
            item.Mensagem.Should().Contain("fases com declaração recusada");
        else
            item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Theory]
    [InlineData(Banca)]
    [InlineData(Importacao)]
    [InlineData(Exigida)]
    [InlineData(Ciclo)]
    public void Item_SemRecusaDaLeitura_NaoNomeiaParte(string codigo)
    {
        ModeloDeFase fase = new ModeloDeFase("HOMOLOGACAO", 1).Homologando(RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", []));
        if (codigo == Ciclo)
            fase = fase.Publicando(ModeloDeFase.Preliminar("RESULTADO"), ModeloDeFase.Definitivo("RESULTADO"));
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(codigo == Exigida ? [] : [fase.Adotada()]);
        ItemConformidade item = Item(codigo, OrigemCandidatos.ImportacaoExterna, cronograma, ComEnem());
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static EtapasDoProcesso ComEnem() => EtapasDoProcesso.Das([new ModeloDeEtapa("ENEM").DoEnem().Adotada()]);

    private static ItemConformidade Item(string codigo, OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        (codigo == Banca || codigo == Importacao ? ConferenciaDasBancas.Itens(origem, cronograma, etapas, NenhumLido)
            : ExigenciaDaHomologacaoPorOrigem.Itens(origem, cronograma, etapas)).Single(item => item.Codigo == codigo);
}
