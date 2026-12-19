namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using System.Reflection;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ParecerNaApuracaoTests
{
    [Theory]
    [InlineData(SituacaoDoParecerNaApuracao.ComParecer, true, true)]
    [InlineData(SituacaoDoParecerNaApuracao.ComParecer, false, false)]
    [InlineData(SituacaoDoParecerNaApuracao.SemParecer, true, false)]
    [InlineData(SituacaoDoParecerNaApuracao.SemParecer, false, true)]
    public void Admite_SituacaoDoParecer_SelecionaLinhaComProposta(SituacaoDoParecerNaApuracao situacao, bool existe, bool esperado)
    {
        LinhaApurada linha = Proposta(existe ? Parecer() : null);
        new FiltroDaApuracao(null, situacao, null).Admite(linha).Should().Be(esperado);
    }

    [Theory]
    [InlineData(SituacaoDoParecerNaApuracao.ComParecer, true, true)]
    [InlineData(SituacaoDoParecerNaApuracao.ComParecer, false, false)]
    [InlineData(SituacaoDoParecerNaApuracao.SemParecer, true, false)]
    [InlineData(SituacaoDoParecerNaApuracao.SemParecer, false, true)]
    public void Admite_SituacaoDoParecer_SelecionaLinhaRecusada(SituacaoDoParecerNaApuracao situacao, bool existe, bool esperado)
    {
        LinhaApurada linha = Recusa(existe ? Parecer() : null);
        linha.Causa.Should().NotBeNull();
        linha.Proposta.Should().BeNull();
        new FiltroDaApuracao(null, situacao, null).Admite(linha).Should().Be(esperado);
    }

    [Fact]
    public void Converter_ParecerVigente_ConservaResultadoMotivoEData()
    {
        DecisaoVigenteDaInscricao parecer = Parecer();
        ParecerVigenteDaApuracaoDto dto = ConversaoDaApuracao.Converter(Proposta(parecer)).ParecerVigente!;
        dto.Resultado.Codigo.Should().Be("INDEFERIDA");
        dto.Resultado.Rotulo.Should().Be("Indeferida");
        dto.MotivoId.Should().Be(parecer.MotivoId);
        dto.DecididoEm.Should().Be(parecer.DecididoEm);
    }

    [Fact]
    public void Converter_SemParecer_RetornaParecerNulo() =>
        ConversaoDaApuracao.Converter(Proposta(null)).ParecerVigente.Should().BeNull();

    [Fact]
    public void Converter_RecusaComParecer_RetornaCausaEParecer()
    {
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(Recusa(Parecer()));
        dto.ApuracaoRecusada.Should().NotBeNull();
        dto.ParecerVigente.Should().NotBeNull();
    }

    [Fact]
    public void ParecerVigenteDaApuracaoDto_PropriedadesPublicas_ContemSomenteDadosPermitidos() =>
        typeof(ParecerVigenteDaApuracaoDto).GetTypeInfo().DeclaredProperties.Where(static propriedade => propriedade.GetMethod?.IsPublic == true).Select(static propriedade => propriedade.Name)
            .Should().BeEquivalentTo("Resultado", "MotivoId", "DecididoEm");

    private static DecisaoVigenteDaInscricao Parecer() =>
        new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, Guid.NewGuid(), null, DateTimeOffset.UnixEpoch);

    private static LinhaApurada Proposta(DecisaoVigenteDaInscricao? parecer) =>
        LinhaApurada.De("A", new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [], null), parecer);

    private static LinhaApurada Recusa(DecisaoVigenteDaInscricao? parecer) =>
        LinhaApurada.De("A", new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("erro", "interno")), parecer);
}
