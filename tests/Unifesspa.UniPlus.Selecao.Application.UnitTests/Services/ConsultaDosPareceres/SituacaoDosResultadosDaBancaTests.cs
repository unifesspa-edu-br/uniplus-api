namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Como a banca vê cada resultado da classificação que a fase dela publica.</summary>
public sealed class SituacaoDosResultadosDaBancaTests
{
    [Fact(DisplayName = "Sem cálculo, o resultado aparece como não calculado, sem totais e sem aceitar parecer nem apontamento")]
    public async Task ListarAsync_SemCalculo_NaoCalculada()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.SemCalculo();

        SituacaoDosPareceresDto resultado = await PreliminarAsync(c);

        resultado.Situacao.Codigo.Should().Be("NAO_CALCULADA");
        (resultado.Calculo, resultado.Totais, resultado.ResultadoPublicado).Should().Be((null, null, false));
        resultado.GruposDeCausas.Should().BeEmpty();
        ConferirAceitacao(resultado, parecer: null, apontamento: null, aceita: (false, false));
    }

    [Fact(DisplayName = "Com o cálculo concluído, a banca vê os totais e os grupos de causas e pode dar parecer e apontar erro")]
    public async Task ListarAsync_CalculoConcluido_AceitaParecerEApontamento()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();

        SituacaoDosPareceresDto resultado = await PreliminarAsync(c);

        resultado.Situacao.Codigo.Should().Be("CALCULADA");
        resultado.Calculo!.Id.Should().Be(c.Parecer.Calculo.Id);
        resultado.Totais!.Inscricoes.Should().Be(c.Parecer.NoCalculo.Length);
        resultado.GruposDeCausas.Select(static grupo => grupo.Inscricoes).Should().Equal(3, 1);
        ConferirAceitacao(resultado, parecer: null, apontamento: null, aceita: (true, true));
    }

    [Fact(DisplayName = "Com o cálculo parado num empate, a banca só pode apontar erro")]
    public async Task ListarAsync_CalculoInterrompido_AceitaSoOApontamento()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.Calcular(ResultadosDaClassificacaoDeTeste.Interrompida(c.Parecer.Pessoas[..3]));

        SituacaoDosPareceresDto resultado = await PreliminarAsync(c);

        resultado.Situacao.Codigo.Should().Be("INTERROMPIDA_POR_EMPATE");
        ConferirAceitacao(resultado, PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim, apontamento: null, aceita: (false, true));
    }

    [Fact(DisplayName = "Se o edital mudou depois do cálculo, a banca não pode dar parecer nem apontar erro, pelo mesmo motivo")]
    public async Task ListarAsync_EditalMudouDepoisDoCalculo_NaoAceitaNenhum()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.MaisRecente(c.Parecer.Calculo.Id, versaoId: Guid.NewGuid());

        SituacaoDosPareceresDto resultado = await PreliminarAsync(c);

        resultado.Situacao.Codigo.Should().Be("CALCULADA");
        ConferirAceitacao(resultado, ParecerDaClassificacaoErrorCodes.CalculoSubstituido, ParecerDaClassificacaoErrorCodes.CalculoSubstituido, (false, false));
    }

    [Fact(DisplayName = "Publicado o preliminar, só ele aparece como publicado e deixa de aceitar parecer e apontamento")]
    public async Task ListarAsync_PreliminarPublicado_SoEleDeixaDeAceitar()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.Publicar(c.Parecer.Calculo.ItemDoEdital);

        IReadOnlyList<SituacaoDosPareceresDto> resultados = await ListarAsync(c);

        resultados.Select(static resultado => resultado.ResultadoPublicado).Should().Equal(true, false);
        ConferirAceitacao(resultados[0], ParecerDaInscricaoErrorCodes.ResultadoJaPublicado,
            ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado, (false, false));
        ConferirAceitacao(resultados[1], parecer: null, apontamento: null, aceita: (true, true));
    }

    [Fact(DisplayName = "A banca vê só os resultados da fase dela, o preliminar primeiro, com os motivos dessa fase, os favoráveis antes")]
    public async Task ListarAsync_VariosResultadosEMotivos_SoOsDaFaseEmOrdem()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        Guid outroFavoravel = c.Parecer.Escolher(SentidoDoMotivo.Favoravel, LugarDaDecisao.DaFase(c.Parecer.Fase.TipoFaseOrigemId));
        c.Parecer.Escolher(SentidoDoMotivo.Favoravel, LugarDaDecisao.DaEtapa(c.Parecer.Etapa.Id));

        IReadOnlyList<SituacaoDosPareceresDto> resultados = await ListarAsync(c);

        resultados.Select(static resultado => resultado.Nome).Should()
            .Equal("Resultado preliminar da classificação", "Resultado definitivo da classificação");
        resultados.Should().AllSatisfy(resultado => resultado.Motivos.Select(static motivo => motivo.MotivoId).Should()
            .Equal(c.Parecer.MotivoFavoravel, outroFavoravel, c.Parecer.MotivoDesfavoravel));
    }

    [Fact(DisplayName = "Se não dá para saber o que já foi publicado, a consulta devolve o erro da leitura")]
    public async Task ListarAsync_PublicacaoIlegivel_DevolveOErro()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.TornarAPublicacaoIlegivel();

        (await c.ResultadosDaFaseAsync()).IsFailure.Should().BeTrue();
    }

    private static async Task<SituacaoDosPareceresDto> PreliminarAsync(CenarioDaConsultaDosPareceres c) => (await ListarAsync(c))[0];

    private static async Task<IReadOnlyList<SituacaoDosPareceresDto>> ListarAsync(CenarioDaConsultaDosPareceres c)
    {
        Result<IReadOnlyList<SituacaoDosPareceresDto>> lidos = await c.ResultadosDaFaseAsync();
        lidos.IsSuccess.Should().BeTrue();
        return lidos.Value!;
    }

    private static void ConferirAceitacao(
        SituacaoDosPareceresDto resultado, string? parecer, string? apontamento, (bool Parecer, bool Apontamento) aceita)
    {
        (resultado.AceitaParecer, resultado.AceitaApontamento).Should().Be(aceita);
        (resultado.MotivoDeNaoAceitar?.Codigo, resultado.MotivoDeNaoAceitarApontamento?.Codigo).Should().Be((parecer, apontamento));
    }
}
