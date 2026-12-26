namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A lista das sessões registra um acesso por inscrição mostrada, antes de ler qualquer dado das pessoas.</summary>
public sealed class RegistroDeAcessoNaListaDeSessoesTests
{
    private const PermissaoSelecao Agendar = PermissaoSelecao.SessoesDaBancaAgendar;
    private const PermissaoSelecao Conduzir = PermissaoSelecao.SessoesDaBancaConduzir;
    private const PermissaoSelecao Consultar = PermissaoSelecao.SessoesDaBancaConsultar;
    private const PermissaoSelecao Registrar = PermissaoSelecao.SessoesDaBancaRegistrarPresenca;

    [Theory(DisplayName = "Há um registro por inscrição, pela permissão do dado mais protegido que a linha mostra")]
    [InlineData(Consultar, Registrar, Registrar, true, true)]
    [InlineData(Conduzir, Registrar, Registrar, true, true)]
    [InlineData(Consultar, null, Consultar, true, false)]
    [InlineData(Agendar, Consultar, Consultar, true, false)]
    [InlineData(Agendar, Registrar, Registrar, true, true)]
    [InlineData(Agendar, null, Consultar, true, false)]
    public async Task Handle_InscricoesMostradas_RegistraCadaUmaUmaVez(
        PermissaoSelecao permissao, PermissaoSelecao? outra, PermissaoSelecao registrada, bool comNome, bool comPresenca)
    {
        (CenarioDasConsultasDaAgenda cenario, SessaoNaAgenda[] sessoes) = Mostrar(permissao, outra);

        ParticipanteDaSessaoDto[] pessoas = [.. (await cenario.ListarAsync()).Itens.SelectMany(static sessao => sessao.Participantes)];

        pessoas.Should().HaveCount(2).And.OnlyContain(pessoa => (pessoa.Nome != null) == comNome && (pessoa.Presenca != null) == comPresenca);
        await cenario.Verificador.ReceivedWithAnyArgs(1).RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await cenario.ConferirRegistroPorAsync(registrada.Codigo, ResourceTiposSelecao.Inscricao, true,
            sessoes[0].Participacoes[0].InscricaoId, sessoes[1].Participacoes[0].InscricaoId);
    }

    [Fact(DisplayName = "O registro vem antes do nome, da presença e do registro que decide a remarcação")]
    public async Task Handle_QuemVeTudo_RegistraAntesDeLer()
    {
        (CenarioDasConsultasDaAgenda cenario, _) = Mostrar(Conduzir, Registrar);

        await cenario.ListarAsync();

        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = cenario.Reader.LerNumerosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = cenario.Reader.ListarPresencasAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = cenario.Reader.ListarRegistrosDaBancaAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Theory(DisplayName = "Sem o registro, a lista não sai e nada das pessoas é lido")]
    [InlineData(Conduzir, Registrar)]
    [InlineData(Consultar, Registrar)]
    [InlineData(Agendar, Registrar)]
    [InlineData(Agendar, null)]
    public async Task Handle_RegistroFalho_RecusaENaoLeNada(PermissaoSelecao permissao, PermissaoSelecao? outra)
    {
        (CenarioDasConsultasDaAgenda cenario, _) = Mostrar(permissao, outra);
        cenario.FalharNoRegistro();

        await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await cenario.Identificacao.DidNotReceiveWithAnyArgs().LerNomesAsync(default, default!, default);
        await cenario.Reader.DidNotReceiveWithAnyArgs().LerNumerosAsync(default!, default);
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarPresencasAsync(default!, default);
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarRegistrosDaBancaAsync(default!, default);
    }

    // Duas sessões, cada uma com uma pessoa presente, e na primeira alguém que já não participa.
    private static (CenarioDasConsultasDaAgenda Cenario, SessaoNaAgenda[] Sessoes) Mostrar(PermissaoSelecao permissao, PermissaoSelecao? outra)
    {
        PermissaoSelecao[] outras = outra is { } tambem ? [tambem] : [];
        if (permissao == Agendar && outra != Consultar) outras = [.. outras, Consultar];
        CenarioDasConsultasDaAgenda cenario = new(permissao, outras: outras);
        if (permissao == Agendar) cenario.LerPor(Consultar);
        SessaoNaAgenda[] sessoes =
        [
            cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", false)),
            cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000003", true)),
        ];
        cenario.Mostrar(sessoes);
        cenario.MostrarPresencas([.. sessoes.Select(static sessao => new PresencaNaAgenda(
            sessao.Participacoes[0].ParticipacaoId, SituacaoDaPresenca.Presente, null, CenarioDaAgendaDeTeste.Inicio, false))]);
        return (cenario, sessoes);
    }
}
