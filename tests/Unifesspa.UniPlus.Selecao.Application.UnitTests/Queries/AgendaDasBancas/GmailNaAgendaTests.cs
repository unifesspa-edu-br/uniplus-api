namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class GmailNaAgendaTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Listar_EnderecoEnviado_ExibeConfirmacao(bool sessao, bool confirmado)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar, out Guid inscricao, out Guid convocacao);
        PrepararEnvio(cenario, inscricao, convocacao, confirmado);
        JsonElement pessoa = await PessoaAsync(cenario, sessao);
        pessoa.GetProperty("gmail").GetString().Should().Be("candidata@gmail.com");
        pessoa.GetProperty("gmailConfirmado").GetBoolean().Should().Be(confirmado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_SemEndereco_OmiteEnderecoEConfirmacao(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar, out _, out _);
        JsonElement pessoa = await PessoaAsync(cenario, sessao);
        pessoa.TryGetProperty("gmail", out _).Should().BeFalse();
        pessoa.TryGetProperty("gmailConfirmado", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_QuemConsulta_NaoLeEndereco(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaConsultar, out _, out _);
        JsonElement pessoa = await PessoaAsync(cenario, sessao);
        pessoa.TryGetProperty("gmail", out _).Should().BeFalse();
        await cenario.Agenda.Agenda.DidNotReceiveWithAnyArgs().ListarEnviosDasConvocacoesAsync(default!, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_QuemAgenda_RegistraAntesDeLerEndereco(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar, out _, out _);
        await PessoaAsync(cenario, sessao);
        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarParaCadaAsync(cenario.Acesso.Decisao, ResourceTiposSelecao.Inscricao,
                Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.Agenda.ListarEnviosDasConvocacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_SemRegistro_NaoLeEndereco(bool sessao)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar, out _, out _);
        cenario.FalharNoRegistro();
        await cenario.Invoking(c => PessoaAsync(c, sessao)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await cenario.Agenda.Agenda.DidNotReceiveWithAnyArgs().ListarEnviosDasConvocacoesAsync(default!, default);
    }

    [Fact]
    public void ToString_ComEndereco_NaoMostraEndereco() =>
        new GmailDaConvocacao("candidata@gmail.com", true).ToString().Should().NotContain("candidata@gmail.com");

    [Fact]
    public async Task Listar_MesmaInscricaoEmOutraConvocacao_UsaEnderecoDaConvocacao()
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(PermissaoSelecao.SessoesDaBancaAgendar, out Guid inscricao, out Guid convocacao);
        Guid outra = Guid.NewGuid();
        cenario.Agenda.Agenda.ListarEnviosDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(
            [new PessoaMarcadaNaSessao(inscricao, convocacao, new HashSet<Guid> { Guid.NewGuid() })]);
        cenario.Respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, RespostasLidas>
        {
            [convocacao] = ConvidadosDasSalasTests.Resposta(inscricao, "candidata@gmail.com"),
            [outra] = ConvidadosDasSalasTests.Resposta(inscricao, "outra@gmail.com")
        });
        (await PessoaAsync(cenario, false)).GetProperty("gmail").GetString().Should().Be("candidata@gmail.com");
        await cenario.Agenda.Agenda.Received(1).ListarEnviosDasConvocacoesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(convocacao)), Arg.Any<CancellationToken>());
    }

    private static CenarioDasConsultasDaAgenda Preparar(PermissaoSelecao permissao, out Guid inscricao, out Guid convocacao)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao);
        SessaoNaAgenda sessao = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("123", true));
        ParticipacaoNaSessao pessoa = sessao.Vigentes.Single();
        inscricao = pessoa.InscricaoId;
        convocacao = pessoa.ConvocacaoId;
        cenario.Mostrar(sessao);
        cenario.MostrarSemSessao(new ConvocacaoSemSessao
        {
            Id = convocacao,
            InscricaoId = inscricao,
            ChamadaId = sessao.Sessao.ChamadaId,
            NumeroInscricao = "123"
        });
        return cenario;
    }

    private static void PrepararEnvio(CenarioDasConsultasDaAgenda cenario, Guid inscricao, Guid convocacao, bool confirmado)
    {
        cenario.Agenda.Agenda.ListarEnviosDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(
            [new PessoaMarcadaNaSessao(inscricao, convocacao, new HashSet<Guid> { Guid.NewGuid() })]);
        cenario.Respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, RespostasLidas> { [convocacao] = ConvidadosDasSalasTests.Resposta(inscricao, "candidata@gmail.com") });
        cenario.Confirmacoes.ListarDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(
            [ConvidadosDasSalasTests.Confirmacao(inscricao, convocacao, confirmado, true)]);
    }

    private static async Task<JsonElement> PessoaAsync(CenarioDasConsultasDaAgenda cenario, bool sessao) =>
        sessao ? JsonSerializer.SerializeToElement((await cenario.ListarAsync()).Itens.Single().Participantes.Single(), JsonSerializerOptions.Web)
            : JsonSerializer.SerializeToElement((await cenario.ListarSemSessaoAsync()).Itens.Single(), JsonSerializerOptions.Web);
}
