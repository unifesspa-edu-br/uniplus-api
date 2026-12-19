namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PrecisaoDaNotaDoEditalTests
{
    [Theory]
    [InlineData(RegraDeArredondamentoDaNota.Truncar, 2, 1.23)]
    [InlineData(RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco, 4, 1.2346)]
    public void Da_ComPrecisaoDeclarada_RecuperaRegraECasas(RegraDeArredondamentoDaNota regra, int casas, decimal esperado)
    {
        DeclaracaoDaClassificacao declaracao = ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with
        {
            RegraArredondamento = ReferenciaRegra.De(regra.Codigo(), "v1", new string('a', 64)),
            CasasArredondamento = casas,
        };
        var precisao = PrecisaoDaNotaDoEdital.Da(ConfiguracaoClassificacao.Criar(declaracao).Value!);
        precisao.Should().Be(new PrecisaoDaNotaDoEdital(regra, casas));
        var media = new MediaPonderada(1.23456m, 1m);
        precisao!.Cortar(media).Should().Be(esperado).And.Be(CorteDaNota.NaPrecisao(media, regra, casas));
    }

    [Fact]
    public void Da_SemClassificacao_DevolveNulo() => PrecisaoDaNotaDoEdital.Da(null).Should().BeNull();

    [Fact]
    public void Da_ClassificacaoImportada_DevolveNulo()
    {
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoImportada()).Value!;
        PrecisaoDaNotaDoEdital.Da(classificacao).Should().BeNull();
    }

    [Fact]
    public void Da_RegraDesconhecida_DevolveNulo()
    {
        DeclaracaoDaClassificacao declaracao = ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with
        {
            RegraArredondamento = ReferenciaRegra.De("REGRA_DESCONHECIDA", "v1", new string('a', 64)),
        };
        PrecisaoDaNotaDoEdital.Da(ConfiguracaoClassificacao.Criar(declaracao).Value!).Should().BeNull();
    }
}
