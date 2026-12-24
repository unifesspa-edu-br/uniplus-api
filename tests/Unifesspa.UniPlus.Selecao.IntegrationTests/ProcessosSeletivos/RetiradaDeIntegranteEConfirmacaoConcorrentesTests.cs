namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class RetiradaDeIntegranteEConfirmacaoConcorrentesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Retirar_ConfirmacaoCriaPortaria_RecusaAposEsperar()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        DesignacaoNaBanca linha = await c.IncluirEmMontagemAsync(banca, new PessoaDaBanca("emissor", "nova"), FuncaoNaBanca.Presidencia);
        await using TransacaoQueRetemBloqueios confirmacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ConfirmarAsync(confirmacao, c, banca, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1))).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result> espera = RetirarAsync(retirada, c, banca, linha.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, retirada.Contexto);
        await confirmacao.ConfirmarAsync();
        (await espera.WaitAsync(EsperaMaxima)).IsFailure.Should().BeTrue();
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Single().PortariaId.Should().NotBeNull();
        (await c.PortariasComNumeroAsync("PORTARIA CONCORRENTE")).Should().Be(1);
    }

    private static Task<Result> RetirarAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b, Guid id)
    {
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, IUserContext _, IUnitOfWork unidade) = Colaboradores(t, b);
        IntegrantesNaComposicaoHandler handler = new(acesso, fases, Repositorio(t, EsperaMaxima),
            Substitute.For<IInscricaoDoSujeitoNoProcesso>(), unidade);
        return handler.Handle(new RetirarIntegranteDaComposicaoCommand(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, id), default);
    }
}
