namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ListarConvocacoesSemSessaoQueryHandlerTests
{
    private readonly CenarioDasConsultasDaAgenda _cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);

    [Fact]
    public async Task Handle_ConvocacoesDaPagina_DevolveAConvocacaoERegistraAsInscricoes()
    {
        ConvocacaoSemSessao primeira = Convocacao("2027000001");
        ConvocacaoSemSessao segunda = Convocacao("2027000002");
        _cenario.MostrarSemSessao(primeira, segunda);
        Guid chamadaId = Guid.CreateVersion7();

        PaginaDaAgenda<ConvocacaoSemSessaoDto> pagina = await _cenario.ListarSemSessaoAsync(chamadaId);

        pagina.Itens.Should().Equal(
            new ConvocacaoSemSessaoDto(primeira.Id, primeira.ChamadaId, "2027000001", CenarioDasConsultasDaAgenda.NomeDe(primeira.InscricaoId)),
            new ConvocacaoSemSessaoDto(segunda.Id, segunda.ChamadaId, "2027000002", CenarioDasConsultasDaAgenda.NomeDe(segunda.InscricaoId)));
        await _cenario.ConferirRegistroAsync(ResourceTiposSelecao.Inscricao, true, primeira.InscricaoId, segunda.InscricaoId);
        await _cenario.Reader.Received(1).ListarConvocacoesSemSessaoAsync(
            new PedidoDaAgenda(_cenario.Agenda.Banca.BancaId, chamadaId, CenarioDasConsultasDaAgenda.PrimeiraPagina), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NinguemSemSessao_DevolveVaziaSemRegistrar()
    {
        _cenario.MostrarSemSessao();

        (await _cenario.ListarSemSessaoAsync()).Itens.Should().BeEmpty();

        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_RegistroDeAcessoFalho_NaoEntregaALista()
    {
        _cenario.MostrarSemSessao(Convocacao("2027000001"));
        _cenario.FalharNoRegistro();

        await _cenario.Invoking(static alvo => alvo.ListarSemSessaoAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await _cenario.Identificacao.DidNotReceiveWithAnyArgs().LerNomesAsync(default, default!, default);
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().PorIdsAsync(default!, default);
    }

    [Fact]
    public async Task Handle_QuemSoConsulta_NaoLeNemDevolveOferta()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.MostrarSemSessao(Convocacao("2027000001"));

        ConvocacaoSemSessaoDto item = (await cenario.ListarSemSessaoAsync()).Itens.Single();

        item.Curso.Should().BeNull();
        item.CidadeDoLocalDeOferta.Should().BeNull();
        await cenario.Convocacoes.DidNotReceiveWithAnyArgs().PorIdsAsync(default!, default);
    }

    private static ConvocacaoSemSessao Convocacao(string numero) =>
        new() { Id = Guid.CreateVersion7(), ChamadaId = Guid.CreateVersion7(), InscricaoId = Guid.CreateVersion7(), NumeroInscricao = numero };
}
