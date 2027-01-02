namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AnteciparFimDaSubstituicaoTests
{
    [Fact]
    public async Task Antecipar_ComGravacao_PublicaBanca()
    {
        Cenario c = new();
        (Result resultado, IEnumerable<object> mensagens) = await c.Servico.Handle(c.Comando, default);
        resultado.IsSuccess.Should().BeTrue();
        RefazerConvitesDasBancas pedido = mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Which;
        pedido.ProcessoSeletivoId.Should().Be(c.Comando.ProcessoId);
        pedido.BancaIds.Should().Equal(c.Comando.BancaId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Antecipar_RecusaOuFalhaAoGravar_NaoPublica(bool recusa)
    {
        Cenario c = new();
        if (recusa) c.Substituicao.AnteciparFim(DateTimeOffset.UtcNow.AddSeconds(-1));
        else c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());
        (Result resultado, IEnumerable<object> mensagens) = await c.Servico.Handle(c.Comando, default);
        resultado.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Antecipar_SemAcesso_NaoCarregaComposicao()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        (await c.Executar()).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Antecipar_ComposicaoNaoEncontradaNoProcessoInformado_RetornaNaoEncontrada()
    {
        Cenario c = new();
        Guid outroProcesso = Guid.NewGuid();
        c.Fases.DaFaseAsync(outroProcesso, c.Comando.FaseId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeDaFase(c.Comando.FaseId, Guid.NewGuid()));
        Result resultado = (await c.Servico.Handle(c.Comando with { ProcessoId = outroProcesso }, default)).Resposta;
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada);
        await c.Repositorio.Received(1).ObterParaAlterarDesignacoesESubstituicoesAsync(outroProcesso, c.Comando.FaseId, null, c.Comando.BancaId, default);
    }

    [Fact]
    public async Task Antecipar_SubstituicaoInexistente_RetornaNaoEncontrada()
    {
        Cenario c = new();
        Result resultado = (await c.Servico.Handle(c.Comando with { SubstituicaoId = Guid.NewGuid() }, default)).Resposta;
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada);
    }

    [Fact]
    public async Task Antecipar_SubstituicaoSemEfeito_Recusa()
    {
        Cenario c = new();
        c.Substituicao.AnteciparFim(DateTimeOffset.UtcNow.AddSeconds(-1));
        (await c.Executar()).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.SubstituicaoSemEfeito);
    }

    [Fact]
    public async Task Antecipar_SubstituicaoVigente_EncurtaEGrava()
    {
        Cenario c = new();
        DateTimeOffset antes = DateTimeOffset.UtcNow;
        (await c.Executar()).IsSuccess.Should().BeTrue();
        c.Substituicao.EncerradaEm.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTimeOffset.UtcNow);
        await c.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Antecipar_ConflitoDeRevisao_DescartaERecusa()
    {
        Cenario c = new();
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());
        (await c.Executar()).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Antecipar_NaEtapa_ConfereAcessoDaEtapa()
    {
        Cenario c = new();
        Guid etapa = Guid.NewGuid();
        c.Fases.DaEtapaAsync(c.Comando.ProcessoId, etapa, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(c.Comando.FaseId, Guid.NewGuid()));
        c.Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(c.Comando.ProcessoId, c.Comando.FaseId, etapa, c.Comando.BancaId, default)
            .ReturnsForAnyArgs(new ComposicaoDaBanca(c.Comando.BancaId, [], [c.Substituicao]));
        (await c.Servico.Handle(c.Comando with { EtapaId = etapa }, default)).Resposta.IsSuccess.Should().BeTrue();
        await c.Fases.Received(1).DaEtapaAsync(c.Comando.ProcessoId, etapa, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ObterComposicao_SubstituicaoExistente_DevolveIdentificador()
    {
        Cenario c = new();
        Result<ComposicaoDaBancaDto> resultado = await ObterComposicaoDaBancaQueryHandler.Handle(
            new(c.Comando.ProcessoId, c.Comando.FaseId, null, c.Comando.BancaId), c.Acesso, c.Fases,
            c.Repositorio, new PortariasDeTeste().Portarias,
            new(Substitute.For<ICadastroDaBancaRepository>(), new(Substitute.For<IProcessoSeletivoRepository>(),
                Substitute.For<Unifesspa.UniPlus.Selecao.Application.Abstractions.IRegistroCodecsEnvelope>()), TimeProvider.System), default);
        resultado.Value!.Substituicoes.Should().ContainSingle().Which.Id.Should().Be(c.Substituicao.Id);
    }

    [Fact]
    public async Task Antecipar_PermissaoEmOutraUnidade_NaoConsultaComposicao()
    {
        Cenario c = new();
        Guid outra = Guid.NewGuid();
        c.Acesso.ExigirAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        c.Acesso.ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == outra),
            Arg.Any<CancellationToken>()).Returns(ResultadoDoAcesso.Permitido);
        (await c.Executar()).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default);
    }

    private sealed class Cenario
    {
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IUnidadeDasBancasNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
        public SubstituicaoNaBanca Substituicao { get; }
        public AnteciparFimDaSubstituicaoCommand Comando { get; }
        public AntecipacaoDoFimDaSubstituicaoHandler Servico { get; }

        public Cenario()
        {
            Guid processo = Guid.NewGuid(), fase = Guid.NewGuid(), banca = Guid.NewGuid();
            DateTimeOffset agora = DateTimeOffset.UtcNow;
            Substituicao = SubstituicaoNaBanca.Criar(banca, Guid.NewGuid(), Guid.NewGuid(),
                PeriodoDaSubstituicao.Criar(agora.AddHours(-1), agora.AddHours(1)), new PessoaDaBanca("emissor", "conta"),
                TextoSensivelCifrado.Reidratar([1]), agora);
            Comando = new(processo, fase, null, banca, Substituicao.Id);
            Fases.DaFaseAsync(processo, fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(processo, fase, null, banca, Arg.Any<CancellationToken>())
                .Returns(new ComposicaoDaBanca(banca, [], [Substituicao]));
            Repositorio.ObterParaLeituraAsync(processo, fase, null, banca, Arg.Any<CancellationToken>())
                .Returns(new ComposicaoDaBanca(banca, [], [Substituicao]));
            Servico = new(AberturaDaComposicaoDeTeste.Montar(Acesso, Fases, Repositorio), TimeProvider.System, Unidade);
        }

        public async Task<Result> Executar() => (await Servico.Handle(Comando, default)).Resposta;
    }
}
