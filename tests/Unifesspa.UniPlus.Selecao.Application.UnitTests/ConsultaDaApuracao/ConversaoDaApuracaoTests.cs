namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using System.Text.Json;
using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

public sealed class ConversaoDaApuracaoTests
{
    [Fact]
    public void Converter_Recusada_OmiteSugestaoAlternativasENumeroNaoPermitido()
    {
        LinhaApurada linha = LinhaApurada.De("A", new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("erro", "interno")));
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(linha, false);
        string json = JsonSerializer.Serialize(dto, JsonSerializerOptions.Web);
        json.Should().Contain("apuracaoRecusada").And.NotContain("numeroInscricao").And.NotContain("sugestao").And.NotContain("alternativas");
    }

    [Theory]
    [InlineData(SugestaoDaHomologacao.Deferir, "DEFERIR", "Sugere deferir")]
    [InlineData(SugestaoDaHomologacao.NaoDeferir, "NAO_DEFERIR", "Não sugere deferir")]
    public void Converter_Sugestao_MapeiaCodigo(SugestaoDaHomologacao sugestao, string codigo, string rotulo)
    {
        LinhaApurada linha = LinhaApurada.De("A", new PropostaDaInscricao(Guid.NewGuid(), sugestao, [], null));
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(linha, true);
        dto.Sugestao!.Codigo.Should().Be(codigo);
        dto.Sugestao.Rotulo.Should().Be(rotulo);
        dto.NumeroInscricao.Should().Be("A");
        string json = JsonSerializer.Serialize(dto, JsonSerializerOptions.Web);
        json.Should().NotContain("cpf").And.NotContain("nome").And.NotContain("nota").And.NotContain("descricao");
    }
    [Theory]
    [InlineData(SituacaoDaCondicao.Cumprida, "CUMPRIDA", "Cumprida")]
    [InlineData(SituacaoDaCondicao.NaoCumprida, "NAO_CUMPRIDA", "Não cumprida")]
    [InlineData(SituacaoDaCondicao.EmApuracao, "EM_APURACAO", "Em apuração")]
    public void Converter_Situacao_MapeiaCodigo(SituacaoDaCondicao situacao, string codigo, string rotulo)
    {
        CondicaoDaApuracaoDto condicao = ConverterCondicao(situacao, EvidenciaDoRetornoDoInep.ComResultado(2025));
        condicao.Situacao.Codigo.Should().Be(codigo);
        condicao.Situacao.Rotulo.Should().Be(rotulo);
        condicao.Posicao.Should().Be(1);
    }

    public static IEnumerable<object[]> Evidencias() =>
    [
        [EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025), "EDICAO_NAO_INDICADA", "Edição não indicada"],
        [EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(2025), "INSCRICOES_AINDA_ABERTAS", "Inscrições ainda abertas"],
        [EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(2025), "INSCRICAO_FORA_DO_ULTIMO_ENVIO", "Fora do último envio da edição"],
        [EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2), "CONSULTA_INCOMPLETA", "Consulta incompleta"],
        [EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2025), "CONSULTA_AINDA_NAO_GERADA", "Consulta ainda não gerada"],
        [EvidenciaDoRetornoDoInep.ConflitoPendente(2025), "CONFLITO_PENDENTE", "Conflito pendente"],
        [EvidenciaDoRetornoDoInep.ComResultado(2025), "COM_RESULTADO", "Com resultado no retorno do INEP"],
        [EvidenciaDoRetornoDoInep.SemResultado(2025), "SEM_RESULTADO", "Sem resultado no retorno do INEP"],
    ];

    [Theory]
    [MemberData(nameof(Evidencias))]
    public void Converter_Evidencia_MapeiaCodigo(EvidenciaDoRetornoDoInep evidencia, string codigo, string rotulo)
    {
        EvidenciaDaCondicaoDto dto = ConverterCondicao(SituacaoDaCondicao.EmApuracao, evidencia).Evidencia;
        dto.Forma.Codigo.Should().Be(codigo);
        dto.Forma.Rotulo.Should().Be(rotulo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Converter_Evidencia_SerializaPartesSomenteQuandoPresentes(bool presentes)
    {
        EvidenciaDoRetornoDoInep evidencia = presentes
            ? EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2)
            : EvidenciaDoRetornoDoInep.ComResultado(2025);
        string json = JsonSerializer.Serialize(ConverterCondicao(SituacaoDaCondicao.EmApuracao, evidencia).Evidencia, JsonSerializerOptions.Web);
        using JsonDocument documento = JsonDocument.Parse(json);
        documento.RootElement.TryGetProperty("partesRecebidas", out JsonElement partes).Should().Be(presentes);
        documento.RootElement.TryGetProperty("totalDePartes", out JsonElement total).Should().Be(presentes);
        if (presentes) { partes.GetInt32().Should().Be(1); total.GetInt32().Should().Be(2); }
    }

    private static CondicaoDaApuracaoDto ConverterCondicao(SituacaoDaCondicao situacao, EvidenciaDoRetornoDoInep evidencia)
    {
        CondicaoDeHomologacao condicao = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2025, null, null).Value!;
        AvaliacaoDaCondicao avaliacao = new(condicao, situacao, evidencia);
        LinhaApurada linha = LinhaApurada.De(null, new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [[avaliacao]], null));
        return ConversaoDaApuracao.Converter(linha, false).Alternativas![0].Condicoes[0];
    }
    [Theory]
    [InlineData(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida, "EVIDENCIA_DA_INSCRICAO_NAO_LIDA", "A evidência do retorno do INEP não foi lida para a inscrição")]
    [InlineData(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida, "EVIDENCIA_DA_EDICAO_NAO_LIDA", "A evidência de uma edição exigida pela regra não foi lida")]
    [InlineData("outro", "ENQUADRAMENTO_INDISPONIVEL", "O enquadramento da inscrição não pôde ser calculado")]
    public void Converter_Recusa_MapeiaCodigo(string erro, string codigo, string rotulo)
    {
        LinhaApurada linha = LinhaApurada.De(null, new InscricaoNaoApurada(Guid.NewGuid(), new DomainError(erro, "interno")));
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(linha, false);
        dto.ApuracaoRecusada!.Codigo.Should().Be(codigo);
        dto.ApuracaoRecusada.Rotulo.Should().Be(rotulo);
    }

    [Fact]
    public void Converter_AlternativasECondicoes_MantemOrdemEPosicoes()
    {
        CondicaoDeHomologacao primeira = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2025, null, null).Value!;
        CondicaoDeHomologacao segunda = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2024, null, null).Value!;
        AvaliacaoDaCondicao avaliacao = new(primeira, SituacaoDaCondicao.Cumprida, EvidenciaDoRetornoDoInep.ComResultado(2025));
        AvaliacaoDaCondicao outra = new(segunda, SituacaoDaCondicao.NaoCumprida, EvidenciaDoRetornoDoInep.SemResultado(2024));
        LinhaApurada linha = LinhaApurada.De(null, new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [[avaliacao, outra], [outra]], null));
        IReadOnlyList<AlternativaDaApuracaoDto> alternativas = ConversaoDaApuracao.Converter(linha, false).Alternativas!;
        alternativas.Select(static item => item.Posicao).Should().Equal(1, 2);
        alternativas[0].Condicoes.Select(static item => (item.Posicao, item.EdicaoDoExame)).Should().Equal((1, 2025), (2, 2024));
        alternativas[1].Condicoes.Single().EdicaoDoExame.Should().Be(2024);
        string json = JsonSerializer.Serialize(ConversaoDaApuracao.Converter(linha, false), JsonSerializerOptions.Web);
        json.Should().NotContain("cpf").And.NotContain("nome").And.NotContain("nota").And.NotContain("descricao");
    }
    [Fact]
    public void ValoresDaApuracao_TodosOsEnums_SaoCobertosPelosCasosDeclarados()
    {
        Enum.GetValues<SugestaoDaHomologacao>().Should().HaveCount(2);
        Enum.GetValues<SituacaoDaCondicao>().Should().HaveCount(3);
        Enum.GetValues<FormaDaEvidenciaDoInep>().Should().HaveCount(8);
        Enum.GetValues<CausaDaRecusaDaApuracao>().Should().HaveCount(3);
    }
}
