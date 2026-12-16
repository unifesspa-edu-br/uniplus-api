namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.ApoioDaSegundaInstancia;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNaSegundaInstanciaTests
{
    private const string Excesso = "cronograma_uma_banca_da_segunda_instancia_por_fase_ou_etapa";
    private static readonly CorretoresDasEtapas NenhumLido = new(new Dictionary<ReferenciaRegra, CorretoresDaRegra>());

    [Theory]
    [InlineData(ItemDaFalta)]
    [InlineData(ItemDaSobra)]
    [InlineData(Excesso)]
    public void Item_ComParteDaEtapaRecusada_NomeiaEtapa(string codigo)
    {
        Cenario cenario = codigo switch
        {
            ItemDaFalta => Montar([], [EtapaQueAdmite()], "etapas[0].bancas"),
            ItemDaSobra => Montar([], [EtapaQueNaoAdmite(DaSegundaInstanciaNaEtapa())], "etapas[0].recursos"),
            _ => Montar([], [EtapaQueAdmite()], "etapas[0].bancas"),
        };
        ItemConformidade item = Item(codigo, cenario.Cronograma, cenario.Etapas);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova\")");
    }

    [Theory]
    [InlineData(ItemDaFalta)]
    [InlineData(ItemDaSobra)]
    [InlineData(Excesso)]
    public void Item_ComTipoDeFaseInexistente_NomeiaPosicaoSemSentinela(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "chave-sentinela", "TIPO-SENTINELA")));
        ItemConformidade item = Item(codigo, Cronograma(lidos), EtapasDoProcesso.Das([]));

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)");
        item.Mensagem.Should().NotContain("TIPO-SENTINELA").And.NotContain("chave-sentinela");
    }

    [Theory]
    [InlineData(ItemDaFalta)]
    [InlineData(ItemDaSobra)]
    [InlineData(Excesso)]
    public void Item_ComDefeitoProprioSemRecusa_NaoNomeiaParte(string codigo)
    {
        Cenario cenario = codigo switch
        {
            ItemDaFalta => Montar([FaseQueAdmite()], []),
            ItemDaSobra => Montar([FaseSemRecurso(DaSegundaInstanciaNaFase())], []),
            _ => Montar([FaseSemRecurso(DaSegundaInstanciaNaFase(), DaSegundaInstanciaNaFase())], []),
        };
        ItemConformidade item = Item(codigo, cenario.Cronograma, cenario.Etapas);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Theory]
    [InlineData(ItemDaFalta)]
    [InlineData(ItemDaSobra)]
    [InlineData(Excesso)]
    public void Item_ComBancasDaFaseRecusadas_NomeiaFase(string codigo)
    {
        Cenario cenario = Montar([codigo == ItemDaSobra ? FaseSemRecurso() : FaseQueAdmite()], [], "fases[0].bancasRequeridas");
        ItemConformidade item = Item(codigo, cenario.Cronograma, cenario.Etapas);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Fase de avaliação\")");
    }

    [Fact]
    public void Sobra_ComRecursoDaEtapaDoAlcanceRecusado_NomeiaEtapa()
    {
        Cenario cenario = Montar([FaseSemRecurso(DaSegundaInstanciaNaFase())], [EtapaQueNaoAdmite()], "etapas[0].recursos");
        ItemConformidade item = Item(ItemDaSobra, cenario.Cronograma, cenario.Etapas);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova\")");
    }

    [Fact]
    public void Falta_ComInstanciaSuperiorRecusadaSemRecusaDaLeitura_NaoNomeiaParte()
    {
        Cenario cenario = Montar([FaseSemRecurso()], [EtapaQueAdmiteSobreItemQueSeEncerra()]);
        ItemConformidade item = Item(ItemDaFalta, cenario.Cronograma, cenario.Etapas);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static ItemConformidade Item(string codigo, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        ConferenciaDasBancas.Itens(null, cronograma, etapas, NenhumLido).Single(item => item.Codigo == codigo);
}
