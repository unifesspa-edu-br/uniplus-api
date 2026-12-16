namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Xunit;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class BancasMantidasNaRetificacaoTests
{
    [Fact]
    public void Ler_RegrasAlteradasNasFasesEEtapas_LeAsBancasMantidasUmaVez()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        AlteracoesDoDocumento alteracoes = new([Mudanca(false, "inscricao", "primeira"), Mudanca(false, "inscricao", "primeira", "suplentes"), Mudanca(true, "prova_objetiva", "etapa")]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(original, configuracao, alteracoes);
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Regra!.Suplentes.Should().Be(1);
        lidas.DasEtapas["prova_objetiva"].Should().ContainSingle().Which.Banca.Valor.Should().Be("etapa");
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_RegraInvalidaNaFase_AcumulaCausasEContinuaNasOutrasBancas()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento invalida = original.Fases[0].Bancas[0] with { PosicaoNoDocumento = 2, RegraDeDeliberacao = Votacao() with { Integrantes = 0, Suplentes = -1 } };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { PosicaoNoDocumento = 4, Bancas = [invalida, original.Fases[0].Bancas[1]] }] };
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([Mudanca(false, "inscricao", "primeira"), Mudanca(false, "inscricao", "segunda")]));
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Banca.Valor.Should().Be("segunda");
        lidas.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/cronograma/fases/4/bancasRequeridas/2/regraDeDeliberacao/integrantes")
            .And.Contain("/cronograma/fases/4/bancasRequeridas/2/regraDeDeliberacao/suplentes");
    }

    [Fact]
    public void Ler_RegraInvalidaNaEtapa_PreservaPonteiroDoDocumento()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento banca = original.Etapas[0].Bancas[0] with { PosicaoNoDocumento = 2, RegraDeDeliberacao = Votacao() with { Suplentes = -1 } };
        DeclaracoesDoDocumento enviado = original with { Etapas = [original.Etapas[0] with { PosicaoNoDocumento = 3, Bancas = [banca] }] };
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([Mudanca(true, "prova_objetiva", "etapa")]));
        lidas.Origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Field.Should().Be("/etapas/3/bancas/2/regraDeDeliberacao/suplentes");
    }

    [Fact]
    public void Ler_RegraRemovida_RetornaNuloSemRecusa()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento banca = original.Fases[0].Bancas[0] with { RegraDeDeliberacao = null };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [banca] }] };
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([Mudanca(false, "inscricao", "primeira")]));
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Regra.Should().BeNull();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_BancasIncluidasOuForaDaConfiguracao_IgnoraMesmoComDiferencas()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento nova = Banca(2, "nova", "ANALISE_RECURSOS", [], Votacao() with { Suplentes = -1 });
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [.. original.Fases[0].Bancas, nova] }, Fase(4, "nova_fase") with { Bancas = [nova] }] };
        AlteracoesDoDocumento alteracoes = new([Mudanca(false, "inscricao", "nova"), Mudanca(false, "nova_fase", "nova"), Mudanca(true, "inexistente", "nova")]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, alteracoes);
        lidas.DasFases.Should().BeEmpty();
        lidas.DasEtapas.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    private static DeclaracoesDoDocumento DocumentoComBancas()
    {
        DeclaracoesDoDocumento documento = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        BancaNoDocumento primeira = Banca(0, "primeira", "ANALISE_RECURSOS", [], Votacao());
        BancaNoDocumento segunda = Banca(1, "segunda", "ANALISE_RECURSOS", [], Votacao());
        BancaNoDocumento etapa = Banca(0, "etapa", "ANALISE_RECURSOS", [], Votacao());
        return documento with { Fases = [documento.Fases[0] with { Bancas = [primeira, segunda] }, documento.Fases[1]], Etapas = [documento.Etapas[0] with { Bancas = [etapa] }] };
    }

    private static AlteracoesDoDocumento.Alteracao Mudanca(bool naEtapa, string lugar, string banca, string? campo = null) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", lugar, $"{(naEtapa ? "bancas" : "bancasRequeridas")}/{banca}/regraDeDeliberacao{(campo is null ? "" : "/" + campo)}", "/exemplo", TipoDaAlteracao.CampoAlterado);

    private static DeclaracaoDaDeliberacao Votacao() => new("COLEGIADA_COM_VOTACAO", 3, 1,
        new(2, "MAIORIA_ABSOLUTA", "VOTO_DA_PRESIDENCIA", "PRESIDENCIA_NO_QUORUM", null));
}
