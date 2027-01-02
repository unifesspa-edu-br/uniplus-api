namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ObterComposicaoDaBancaQueryHandlerTests
{
    [Fact]
    public async Task Handle_SemAcesso_NaoConsultaABanca()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<ComposicaoDaBancaDto> resultado = await c.Consultar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaLeituraAsync(default, default, default, default, default);
        await c.Cadastros.DidNotReceiveWithAnyArgs().ListarParaLeituraAsync(default, default!, default);
        await c.Processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_RepositorioSemComposicao_RetornaNaoEncontradoSemCarregarPortarias()
    {
        Cenario c = new();
        Result<ComposicaoDaBancaDto> resultado = await c.Consultar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.Received(1).ObterParaLeituraAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>());
        await c.Portarias.Portarias.DidNotReceiveWithAnyArgs().ListarCitadasAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_Composicao_ProjetaDadosPermitidosERevogacao()
    {
        Cenario c = new();
        SubstituicaoNaBanca substituicao = PrepararComposicao(c);
        Result<ComposicaoDaBancaDto> resultado = await c.Consultar();
        resultado.Value!.ConsultadaEm.Should().Be(c.Agora);
        DesignacaoDaComposicaoDto linha = resultado.Value.Designacoes.Single();
        ConferirCodigosERotulos(linha);
        linha.Vigente.Should().BeFalse();
        linha.Portaria.Should().Be("1/2026");
        linha.PortariaId.Should().Be(c.PortariaId);
        linha.PessoaDaPortariaId.Should().Be(c.PessoaDaPortariaId);
        resultado.Value.Substituicoes.Single().DesignacaoSubstituidaId.Should().Be(substituicao.DesignacaoSubstituidaId);
        string json = JsonSerializer.Serialize(resultado.Value);
        json.Should().NotContain("motivo").And.NotContain("emissor").And.NotContain("conta");
    }

    [Fact]
    public async Task Handle_ComOutraPortariaNoProcesso_PedeSoACitadaNaComposicao()
    {
        Cenario c = new();
        PrepararComposicao(c);
        Guid outra = c.Portarias.ComPessoa(c.Processo, "outra-conta", [Guid.NewGuid()]).Portaria.Id;

        Result<ComposicaoDaBancaDto> resultado = await c.Consultar();

        resultado.Value!.Designacoes.Single().Portaria.Should().Be("1/2026");
        await c.Portarias.Portarias.Received(1).ListarCitadasAsync(
            c.Processo,
            Arg.Is<IReadOnlyCollection<(Guid PortariaId, PessoaDaBanca Pessoa)>>(
                citacoes => citacoes.Count == 1 && citacoes.All(citacao => citacao.PortariaId != outra)),
            Arg.Any<CancellationToken>());
        await c.Portarias.Portarias.DidNotReceiveWithAnyArgs().ListarAsync(default, default);
    }

    private static void ConferirCodigosERotulos(DesignacaoDaComposicaoDto linha)
    {
        linha.Titularidade.Codigo.Should().Be("TITULAR");
        linha.Titularidade.Rotulo.Should().Be("Titular");
        linha.Funcao.Codigo.Should().Be("INTEGRANTE");
        linha.Funcao.Rotulo.Should().Be("Integrante");
        linha.Estado.Codigo.Should().Be("REVOGADA");
        linha.Estado.Rotulo.Should().Be("Revogada");
    }

    [Theory]
    [InlineData(false, false, "EM_MONTAGEM", "Em montagem")]
    [InlineData(true, false, "DESIGNADA", "Designada")]
    [InlineData(true, true, "REVOGADA", "Revogada")]
    public async Task Handle_EstadoDaDesignacao_ProjetaCodigoERotulo(bool designada, bool revogada, string codigo, string rotulo)
    {
        Cenario c = new();
        PessoaDaBanca pessoa = new("emissor-tecnico", "conta-tecnica", "Integrante");
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(c.Banca, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, c.Agora.AddDays(-2));
        if (designada) { designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), pessoa, c.Agora.AddDays(-2)); }
        if (revogada) { designacao.Revogar(pessoa, c.Agora.AddDays(-1)); }
        c.Repositorio.ObterParaLeituraAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(c.Banca, [designacao], []));

        Result<ComposicaoDaBancaDto> resultado = await c.Consultar();

        resultado.Value!.Designacoes.Single().Estado.Codigo.Should().Be(codigo);
        resultado.Value.Designacoes.Single().Estado.Rotulo.Should().Be(rotulo);
    }

    private static SubstituicaoNaBanca PrepararComposicao(Cenario c)
    {
        PessoaDaBanca pessoa = new("emissor-tecnico", "conta-tecnica", "Integrante");
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(c.Banca, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, c.Agora.AddDays(-2));
        (PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa) cadastrada = c.Portarias.ComPessoa(c.Processo, pessoa.ContaId, [Guid.NewGuid()], emissor: pessoa.Emissor);
        c.PortariaId = cadastrada.Portaria.Id;
        c.PessoaDaPortariaId = cadastrada.Pessoa.Id;
        designacao.Designar(c.PortariaId, Guid.NewGuid(), pessoa, c.Agora.AddDays(-2));
        designacao.Revogar(pessoa, c.Agora.AddDays(-1));
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(c.Banca, Guid.NewGuid(), Guid.NewGuid(),
            PeriodoDaSubstituicao.Criar(c.Agora.AddDays(-2), c.Agora), pessoa, TextoSensivelCifrado.Reidratar([1, 2, 3]), c.Agora.AddDays(-2));
        c.Repositorio.ObterParaLeituraAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(c.Banca, [designacao], [substituicao]));
        return substituicao;
    }

    private sealed class Cenario
    {
        public Guid Processo { get; } = Guid.NewGuid();
        public Guid Fase { get; } = Guid.NewGuid();
        public Guid Banca { get; } = Guid.NewGuid();
        public Guid PortariaId { get; set; }
        public Guid PessoaDaPortariaId { get; set; }
        public DateTimeOffset Agora { get; } = new(2026, 1, 10, 0, 0, 0, TimeSpan.Zero);
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
        public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
        public PortariasDeTeste Portarias { get; } = new();
        private readonly IUnidadeDasBancasNaVersaoVigente _fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

        public Cenario()
        {
            _fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(Fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            _relogio.GetUtcNow().Returns(Agora);
        }
        public Task<Result<ComposicaoDaBancaDto>> Consultar() => ObterComposicaoDaBancaQueryHandler.Handle(
            new(Processo, Fase, null, Banca), Acesso, _fases, Repositorio, Portarias.Portarias,
            new(Cadastros, new(Processos, Substitute.For<IRegistroCodecsEnvelope>()), _relogio), CancellationToken.None);
    }
}
