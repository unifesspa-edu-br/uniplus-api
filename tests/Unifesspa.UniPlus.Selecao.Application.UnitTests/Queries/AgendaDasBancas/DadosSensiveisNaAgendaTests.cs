namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class DadosSensiveisNaAgendaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Listar_QuemConduz_RegistraConducao(bool sessao) =>
        ConferirAsync(sessao, PermissaoSelecao.SessoesDaBancaConduzir, true, PermissaoSelecao.SessoesDaBancaConduzir);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Listar_UnidadeComPermissao_RegistraDadosSensiveis(bool sessao) =>
        ConferirAsync(sessao, PermissaoSelecao.SessoesDaBancaAgendar, true, PermissaoSelecao.DadosSensiveisConsultar,
            PermissaoSelecao.DadosSensiveisConsultar);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Listar_UnidadeSemPermissao_RegistraAgendamento(bool sessao) =>
        ConferirAsync(sessao, PermissaoSelecao.SessoesDaBancaAgendar, false, PermissaoSelecao.SessoesDaBancaAgendar);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Listar_IntegranteQueAgenda_RegistraDesignacao(bool sessao) =>
        ConferirAsync(sessao, PermissaoSelecao.SessoesDaBancaAgendar, true, PermissaoSelecao.SessoesDaBancaConsultar,
            PermissaoSelecao.SessoesDaBancaConsultar);

    [Fact]
    public Task Listar_QuemSoConsulta_RegistraConsulta() =>
        ConferirAsync(true, PermissaoSelecao.SessoesDaBancaConsultar, true, PermissaoSelecao.SessoesDaBancaConsultar);

    [Fact]
    public Task Listar_QuemRegistraPresenca_RegistraAcesso() =>
        ConferirAsync(true, PermissaoSelecao.SessoesDaBancaRegistrarPresenca, true, PermissaoSelecao.SessoesDaBancaRegistrarPresenca);

    private static async Task ConferirAsync(bool sessao, PermissaoSelecao entrada, bool podeVer, PermissaoSelecao registrada,
        params PermissaoSelecao[] outras)
    {
        CenarioDasConsultasDaAgenda cenario = Preparar(entrada, outras);
        await cenario.DecidirDadosSensiveisAsync();
        if (sessao) await cenario.ListarAsync();
        else await cenario.ListarSemSessaoAsync();
        cenario.Acesso.PodeVerDadosSensiveis.Should().Be(podeVer);
        ConferirOrdem(cenario, registrada);
        string codigo = registrada.Codigo;
        await cenario.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Requisito.Permissao == codigo), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), true, Arg.Any<CancellationToken>());
        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    private static void ConferirOrdem(CenarioDasConsultasDaAgenda cenario, PermissaoSelecao registrada)
    {
        string codigo = registrada.Codigo;
        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarParaCadaAsync(Arg.Is<DecisaoPermitida>(d => d.Requisito.Permissao == codigo),
                ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    private static CenarioDasConsultasDaAgenda Preparar(PermissaoSelecao entrada, PermissaoSelecao[] outras)
    {
        CenarioDasConsultasDaAgenda cenario = new(entrada, outras: outras);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("123", true)));
        cenario.MostrarSemSessao(new ConvocacaoSemSessao
        {
            Id = Guid.CreateVersion7(),
            ChamadaId = Guid.CreateVersion7(),
            InscricaoId = Guid.CreateVersion7(),
            NumeroInscricao = "123"
        });
        return cenario;
    }
}
