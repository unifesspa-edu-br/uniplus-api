namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>
/// O que o PSR e a Medicina de 2027 publicaram em produção, conferido contra as regras que o cálculo da classificação conhece: as da
/// nota, da eliminação, do desempate e do acréscimo são conhecidas, e a retificação dos dois precisa trazer o que falta.
/// </summary>
public sealed class CalculoDosProcessosPublicadosEmProducaoTests
{
    [Theory(DisplayName = "O cálculo conhece todas as regras de nota, eliminação, desempate e acréscimo que o processo publicou")]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void SemCalculo_RegrasPublicadas_NaoFaltaNenhuma(string processo)
    {
        ConfiguracaoPublicada publicada = Publicada(processo);

        RegrasDoCalculoDaClassificacao.SemCalculo(publicada.Avaliacao, publicada.Vagas).Should().BeEmpty();
        publicada.Avaliacao.CriteriosDesempate.Select(static criterio => criterio.Regra.Codigo)
            .Should().Equal("DESEMPATE_MAIOR_NOTA_AREA_ENEM", "DESEMPATE_MAIOR_IDADE");
    }

    [Theory(DisplayName = "Antes da retificação, o processo ainda não se classifica: falta o preenchimento das vagas e há homologação das inscrições")]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Da_PublicacaoSemRetificacao_AindaNaoSeClassifica(string processo)
    {
        ConfiguracaoPublicada publicada = Publicada(processo);

        Action classificar = () => RegrasDaClassificacaoDoProcesso.Da(publicada.Avaliacao, publicada.Vagas);

        classificar.Should().Throw<InvalidOperationException>().WithMessage("*não declara o preenchimento das vagas*");
        publicada.Cronograma.CronogramaFases.Should().ContainSingle(static fase => fase.RegraDeHomologacao != null);
    }

    [Theory(DisplayName = "O cálculo conhece as três regras de preenchimento das vagas previstas para a retificação dos dois processos")]
    [InlineData("OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v2")]
    [InlineData("QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v1")]
    [InlineData("REMANEJAMENTO_NA_HORA", "v1")]
    public void Possui_RegraDaRetificacao_Conhece(string codigo, string versao) =>
        OcupacaoDaOferta.Possui(codigo, versao).Should().BeTrue();

    private static ConfiguracaoPublicada Publicada(string processo)
    {
        byte[] bytes = File.ReadAllBytes(Path.Join(
            AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", $"{processo}-publicado-em-producao.envelope.json"));
        string hash = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(
            VersaoConfiguracao.Abrir(Guid.CreateVersion7(), documento, Guid.CreateVersion7(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        return lido.Value!.Configuracao;
    }
}
