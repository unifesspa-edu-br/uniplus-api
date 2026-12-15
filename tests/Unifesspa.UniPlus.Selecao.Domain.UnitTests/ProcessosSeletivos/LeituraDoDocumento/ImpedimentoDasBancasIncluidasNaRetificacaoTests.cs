namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ImpedimentoDasBancasIncluidasNaRetificacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void Ler_BancaNovaDaFase_PreservaADeclaracaoDeImpedimento(bool? declarado)
    {
        DeclaracoesDoDocumento original = DocumentoComMotivos();
        ConfiguracaoDeclarada configuracao = LerConfiguracao(original).Configuracao;
        BancaNoDocumento banca = Banca(0, "nova", "ANALISE_RECURSOS", []);
        banca = banca with { ImpedeQuemAvaliouDeJulgarORecurso = declarado };
        FaseNoDocumento fase = original.Fases[0] with { Bancas = [banca] };

        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(original with { Fases = [fase, original.Fases[1]] }, CadastrosDaConfiguracaoLida(), configuracao);

        lidas.Origem.PartesRecusadas.Should().BeEmpty();
        lidas.DasFases[fase.Chave].Should().ContainSingle().Which.Item.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(declarado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void Ler_BancaNovaDaEtapa_PreservaADeclaracaoDeImpedimento(bool? declarado)
    {
        DeclaracoesDoDocumento original = DocumentoComMotivos();
        ConfiguracaoDeclarada configuracao = LerConfiguracao(original).Configuracao;
        BancaNoDocumento banca = BancaDaEtapa(0, "nova", TipoDeBancaAvaliadora);
        banca = banca with { ImpedeQuemAvaliouDeJulgarORecurso = declarado };
        EtapaNoDocumento etapa = original.Etapas.Single() with { Bancas = [banca] };

        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(original with { Etapas = [etapa] }, CadastrosDaConfiguracaoLida(), configuracao);

        lidas.Origem.PartesRecusadas.Should().BeEmpty();
        lidas.DasEtapas[etapa.Chave].Should().ContainSingle().Which.Item.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(declarado);
    }
}
