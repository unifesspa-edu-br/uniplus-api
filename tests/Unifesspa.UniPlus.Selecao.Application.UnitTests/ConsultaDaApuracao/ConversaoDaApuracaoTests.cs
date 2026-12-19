namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class ConversaoDaApuracaoTests
{
    [Fact]
    public void Converter_Recusada_OmiteSugestaoEAlternativas()
    {
        LinhaApurada linha = LinhaApurada.De("A", new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("erro", "interno")));
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(linha);
        string json = JsonSerializer.Serialize(dto, JsonSerializerOptions.Web);
        json.Should().Contain("apuracaoRecusada").And.Contain("numeroInscricao").And.NotContain("sugestao").And.NotContain("alternativas");
    }

    [Fact]
    public void Converter_Sugestao_MapeiaCodigo()
    {
        LinhaApurada linha = LinhaApurada.De("A", new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [], null));
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(linha);
        dto.Sugestao!.Codigo.Should().Be(SugestaoDaHomologacao.Deferir.Codigo());

        dto.NumeroInscricao.Should().Be("A");
        string json = JsonSerializer.Serialize(dto, JsonSerializerOptions.Web);
        json.Should().NotContain("cpf").And.NotContain("nome").And.NotContain("nota").And.NotContain("descricao");
    }
    [Fact]
    public void Converter_Situacao_MapeiaCodigo()
    {
        CondicaoDaApuracaoDto condicao = ConverterCondicao(SituacaoDaCondicao.Cumprida, EvidenciaDoRetornoDoInep.ComResultado(2025));
        condicao.Situacao.Codigo.Should().Be(SituacaoDaCondicao.Cumprida.Codigo());
        condicao.Posicao.Should().Be(1);
    }

    [Fact]
    public void Converter_Evidencia_MapeiaCodigo()
    {
        EvidenciaDaCondicaoDto dto = ConverterCondicao(SituacaoDaCondicao.EmApuracao, EvidenciaDoRetornoDoInep.ComResultado(2025)).Evidencia;
        dto.Forma.Codigo.Should().Be(FormaDaEvidenciaDoInep.ComResultado.Codigo());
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
        return ConversaoDaApuracao.Converter(linha).Alternativas![0].Condicoes[0];
    }

    [Theory]
    [InlineData(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida, "EVIDENCIA_DA_INSCRICAO_NAO_LIDA")]
    [InlineData(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida, "EVIDENCIA_DA_EDICAO_NAO_LIDA")]
    [InlineData("outro", "ENQUADRAMENTO_INDISPONIVEL")]
    public void Converter_Recusa_MapeiaCodigo(string erro, string codigo)
    {
        LinhaApurada linha = LinhaApurada.De(null, new InscricaoNaoApurada(Guid.NewGuid(), new DomainError(erro, "interno")));
        ApuracaoDaInscricaoDto dto = ConversaoDaApuracao.Converter(linha);
        dto.ApuracaoRecusada!.Codigo.Should().Be(codigo);
    }

    [Fact]
    public void Converter_AlternativasECondicoes_MantemOrdemEPosicoes()
    {
        CondicaoDeHomologacao primeira = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2025, null, null).Value!;
        CondicaoDeHomologacao segunda = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2024, null, null).Value!;
        AvaliacaoDaCondicao avaliacao = new(primeira, SituacaoDaCondicao.Cumprida, EvidenciaDoRetornoDoInep.ComResultado(2025));
        AvaliacaoDaCondicao outra = new(segunda, SituacaoDaCondicao.NaoCumprida, EvidenciaDoRetornoDoInep.SemResultado(2024));
        LinhaApurada linha = LinhaApurada.De(null, new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [[avaliacao, outra], [outra]], null));
        IReadOnlyList<AlternativaDaApuracaoDto> alternativas = ConversaoDaApuracao.Converter(linha).Alternativas!;
        alternativas.Select(static item => item.Posicao).Should().Equal(1, 2);
        alternativas[0].Condicoes.Select(static item => (item.Posicao, item.EdicaoDoExame)).Should().Equal((1, 2025), (2, 2024));
        alternativas[1].Condicoes.Single().EdicaoDoExame.Should().Be(2024);
        string json = JsonSerializer.Serialize(ConversaoDaApuracao.Converter(linha), JsonSerializerOptions.Web);
        json.Should().NotContain("cpf").And.NotContain("nome").And.NotContain("nota").And.NotContain("descricao");
    }

    [Theory]
    [InlineData(SugestaoDaHomologacao.Deferir, "DEFERIR")]
    [InlineData(SugestaoDaHomologacao.NaoDeferir, "NAO_DEFERIR")]
    public void Sugestao_Valor_PossuiCodigoDeclarado(SugestaoDaHomologacao valor, string codigo) => valor.Codigo().Should().Be(codigo);

    [Theory]
    [InlineData(SituacaoDaCondicao.Cumprida, "CUMPRIDA")]
    [InlineData(SituacaoDaCondicao.NaoCumprida, "NAO_CUMPRIDA")]
    [InlineData(SituacaoDaCondicao.EmApuracao, "EM_APURACAO")]
    public void Situacao_Valor_PossuiCodigoDeclarado(SituacaoDaCondicao valor, string codigo) => valor.Codigo().Should().Be(codigo);

    [Theory]
    [InlineData(FormaDaEvidenciaDoInep.EdicaoNaoIndicada, "EDICAO_NAO_INDICADA")]
    [InlineData(FormaDaEvidenciaDoInep.InscricoesAindaAbertas, "INSCRICOES_AINDA_ABERTAS")]
    [InlineData(FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio, "INSCRICAO_FORA_DO_ULTIMO_ENVIO")]
    [InlineData(FormaDaEvidenciaDoInep.ConsultaIncompleta, "CONSULTA_INCOMPLETA")]
    [InlineData(FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada, "CONSULTA_AINDA_NAO_GERADA")]
    [InlineData(FormaDaEvidenciaDoInep.ConflitoPendente, "CONFLITO_PENDENTE")]
    [InlineData(FormaDaEvidenciaDoInep.ComResultado, "COM_RESULTADO")]
    [InlineData(FormaDaEvidenciaDoInep.SemResultado, "SEM_RESULTADO")]
    public void FormaDaEvidencia_Valor_PossuiCodigoDeclarado(FormaDaEvidenciaDoInep valor, string codigo) => valor.Codigo().Should().Be(codigo);

    [Theory]
    [InlineData(CausaDaRecusaDaApuracao.EvidenciaDaInscricaoNaoLida, "EVIDENCIA_DA_INSCRICAO_NAO_LIDA")]
    [InlineData(CausaDaRecusaDaApuracao.EvidenciaDaEdicaoNaoLida, "EVIDENCIA_DA_EDICAO_NAO_LIDA")]
    [InlineData(CausaDaRecusaDaApuracao.EnquadramentoIndisponivel, "ENQUADRAMENTO_INDISPONIVEL")]
    public void CausaDaRecusa_Valor_PossuiCodigoDeclarado(CausaDaRecusaDaApuracao valor, string codigo) => valor.Codigo().Should().Be(codigo);

    [Theory]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Deferida, "DEFERIDA")]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, "INDEFERIDA")]
    public void ResultadoDaDecisao_Valor_PossuiCodigoDeclarado(ResultadoDaDecisaoDaHomologacao valor, string codigo) => valor.Codigo().Should().Be(codigo);
}
