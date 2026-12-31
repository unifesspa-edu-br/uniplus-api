namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class ProjecaoDosDadosSensiveisNaAgendaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_QuemConduz_TrazModalidadeEDeficienciasVazias(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaConduzir);
        JsonElement pessoa = await PessoaAsync(cenario, sessao);
        pessoa.GetProperty("Modalidade").GetProperty("Codigo").GetString().Should().Be("AC");
        pessoa.GetProperty("Modalidade").GetProperty("Nome").GetString().Should().NotBeNullOrWhiteSpace().And.NotBe("Nome anterior");
        pessoa.GetProperty("Deficiencias").GetArrayLength().Should().Be(0);
        await cenario.Respostas.Received(1).LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_UnidadeComPermissao_TrazDadosSensiveis(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar, outras: [PermissaoSelecao.DadosSensiveisConsultar]);
        await cenario.DecidirDadosSensiveisAsync();
        JsonElement pessoa = await PessoaAsync(cenario, sessao);
        pessoa.GetProperty("Modalidade").GetProperty("Codigo").GetString().Should().Be("AC");
        pessoa.GetProperty("Deficiencias").GetArrayLength().Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_ComDeficienciaDeclarada_TrazCodigoENome(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaConduzir);
        CenarioDosDadosAnalisados dados = new();
        dados.Publicar([]);
        cenario.Respostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[dados.Lida(chamada.Arg<RespostasPedidas>(),
                comVariosValores: new Dictionary<string, string[]> { ["TIPO_DEFICIENCIA"] = ["VISUAL"] })
                with { InscricaoId = chamada.Arg<IReadOnlyCollection<Guid>>().Single() }]);
        JsonElement deficiencia = (await PessoaAsync(cenario, sessao)).GetProperty("Deficiencias")[0];
        deficiencia.GetProperty("Codigo").GetString().Should().Be("VISUAL");
        deficiencia.GetProperty("Nome").GetString().Should().Be("VISUAL");
    }

    [Fact]
    public async Task Listar_SegundaOpcao_UsaModalidadeDaConvocacao()
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaConduzir, "LI_PCD");
        JsonElement pessoa = await PessoaAsync(cenario, false);
        pessoa.GetProperty("Modalidade").GetProperty("Codigo").GetString().Should().Be("LI_PCD");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_UnidadeSemPermissao_OmiteENaoLeDeficiencias(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar);
        JsonElement pessoa = await PessoaAsync(cenario, sessao);
        pessoa.TryGetProperty("Modalidade", out _).Should().BeFalse();
        pessoa.TryGetProperty("Deficiencias", out _).Should().BeFalse();
        await cenario.Respostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);
    }

    [Fact]
    public async Task Listar_QuemSoConsulta_OmiteCamposNovos()
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaConsultar);
        JsonElement pessoa = await PessoaAsync(cenario, true);
        foreach (string campo in new[] { "Modalidade", "Deficiencias", "Curso", "CidadeDoLocalDeOferta", "Gmail" })
            pessoa.TryGetProperty(campo, out _).Should().BeFalse();
        await cenario.Respostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);
    }

    private static CenarioDasConsultasDaAgenda Preparar(PermissaoSelecao permissao, string modalidade = "AC", params PermissaoSelecao[] outras)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao, outras: outras);
        SessaoNaAgenda sessao = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("123", true));
        ParticipacaoNaSessao participante = sessao.Vigentes.Single();
        ConvocacaoSemSessao convocacao = OfertasNaAgendaTests.ConvocacaoDaSessao(sessao, participante);
        ConvocacaoView view = OfertasNaAgendaTests.Preparar(cenario, convocacao, "Curso de teste", "Cidade de teste", modalidade);
        cenario.Convocacoes.PorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([view]);
        cenario.Mostrar(sessao);
        cenario.MostrarSemSessao(convocacao);
        return cenario;
    }

    private static async Task<JsonElement> PessoaAsync(CenarioDasConsultasDaAgenda cenario, bool sessao) =>
        sessao ? JsonSerializer.SerializeToElement((await cenario.ListarAsync()).Itens.Single().Participantes.Single())
            : JsonSerializer.SerializeToElement((await cenario.ListarSemSessaoAsync()).Itens.Single());
}
