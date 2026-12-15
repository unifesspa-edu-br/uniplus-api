namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class SubstituicaoNaBancaConcorrenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Registrar_ExecucoesSimultaneasComSobreposicao_UmaGravaEOutraRecusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using UniPlusDbContext primeiro = fixture.CreateDbContext();
        await using UniPlusDbContext segundo = fixture.CreateDbContext();
        IUniPlusEncryptionService cifra = CriarCifraSincronizada();
        RegistrarSubstituicaoNaBancaCommand comando = new(cenario.ProcessoId, cenario.Banca.FaseId, null,
            cenario.Banca.BancaId, cenario.Presidencia.Id, cenario.VicePresidencia.Id,
            CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(2), CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(4), "motivo");
        RegistroDaSubstituicaoNaBancaHandler servico1 = CriarServico(primeiro, cifra, comando);
        RegistroDaSubstituicaoNaBancaHandler servico2 = CriarServico(segundo, cifra, comando);
        Result<Guid>[] resultados = await Task.WhenAll(servico1.Handle(comando, default), servico2.Handle(comando, default));
        resultados.Count(r => r.IsSuccess).Should().Be(1);
        resultados.Single(r => r.IsFailure).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PeriodoSobreposto);
    }

    private static IUniPlusEncryptionService CriarCifraSincronizada()
    {
        TaskCompletionSource prontas = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int quantidade = 0;
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(default!, default!, default).ReturnsForAnyArgs(async _ =>
        {
            if (Interlocked.Increment(ref quantidade) == 2) { prontas.SetResult(); }
            await prontas.Task.WaitAsync(TimeSpan.FromSeconds(20));
            return new byte[] { 1, 2, 3 };
        });
        return cifra;
    }

    private static RegistroDaSubstituicaoNaBancaHandler CriarServico(UniPlusDbContext contexto, IUniPlusEncryptionService cifra,
        RegistrarSubstituicaoNaBancaCommand comando)
    {
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        IUnidadeDaFaseNaVersaoVigente fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        fases.DaFaseAsync(comando.ProcessoId, comando.FaseId, default).ReturnsForAnyArgs(new UnidadeDaFase(comando.FaseId, Guid.NewGuid()));
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns("emissor");
        usuario.UserId.Returns("conta");
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(info => contexto.SaveChangesAsync(info.Arg<CancellationToken>()));
        unidade.When(u => u.DescartarAlteracoesNaoSalvas()).Do(_ => contexto.ChangeTracker.Clear());
        AtuacoesDaSubstitutaNasBancas atuacoes = new(Substitute.For<IProcessoSeletivoRepository>(),
            Substitute.For<IRegistroCodecsEnvelope>(), new AtuacoesDaPessoaNasBancas(contexto));
        return new RegistroDaSubstituicaoNaBancaHandler(acesso, fases, new ComposicaoDaBancaRepository(contexto, cifra), atuacoes, usuario,
            new RelogioFixo(CenarioDeDesignacaoParaAutorizacao.Inicio), unidade);
    }
}
