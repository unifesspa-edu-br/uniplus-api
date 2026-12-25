namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IntegranteNaComposicaoTests
{
    [Fact]
    public async Task Incluir_SemAcesso_NaoConsultaComposicao()
    {
        Cenario cenario = new();
        cenario.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await cenario.Incluir();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Incluir_InscricaoEnviada_RecusaInclusao()
    {
        Cenario cenario = new();
        cenario.Inscricoes.TemInscricaoEnviadaAsync("emissor", "conta", cenario.Processo, CancellationToken.None).Returns(true);
        Result<Guid> resultado = await cenario.Incluir();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso);
        await cenario.Inscricoes.Received(1).TemInscricaoEnviadaAsync("emissor", "conta", cenario.Processo, CancellationToken.None);
        cenario.Repositorio.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Theory]
    [InlineData("outro-emissor", "conta")]
    [InlineData("emissor", "outra-conta")]
    public async Task Incluir_InscricaoDeOutraPessoa_NaoRecusaInclusao(string emissor, string conta)
    {
        Cenario cenario = new();
        cenario.Inscricoes.TemInscricaoEnviadaAsync("emissor", "conta", cenario.Processo, CancellationToken.None).Returns(true);
        Result<Guid> resultado = await cenario.Incluir(emissor: emissor, conta: conta);
        resultado.IsSuccess.Should().BeTrue();
        await cenario.Inscricoes.Received(1).TemInscricaoEnviadaAsync(emissor, conta, cenario.Processo, CancellationToken.None);
    }

    [Fact]
    public async Task Incluir_DadosValidos_AdicionaEGrava()
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.Incluir();
        resultado.IsSuccess.Should().BeTrue();
        cenario.Repositorio.Received(1).Adicionar(Arg.Is<DesignacaoNaBanca>(d => d.Id == resultado.Value));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Incluir_ViolacoesSimultaneas_AcumulaNaOrdem()
    {
        Cenario cenario = new();
        cenario.Inscricoes.TemInscricaoEnviadaAsync(default!, default!, default, default).ReturnsForAnyArgs(true);
        Result<Guid> resultado = await cenario.Incluir(invalido: true);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.FuncaoIncompativel,
            ComposicaoDaBancaErrorCodes.VigenciaInvalida, ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso);
    }

    [Fact]
    public async Task Incluir_AcessoNegadoComEmissorVazio_RecusaPeloAcessoSemLer()
    {
        Cenario cenario = new();
        cenario.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await cenario.Incluir(emissor: "");
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Incluir_EmissorVazioEVigenciaInvalida_SomaAsDuasRecusasSemConsultarInscricao()
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.Incluir(invalido: true, emissor: " ");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.IdentificacaoDaPessoaInvalida,
            ComposicaoDaBancaErrorCodes.FuncaoIncompativel, ComposicaoDaBancaErrorCodes.VigenciaInvalida);
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TemInscricaoEnviadaAsync(default!, default!, default, default);
        cenario.Repositorio.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Theory]
    [InlineData("", "conta", "emissor")]
    [InlineData("emissor", "con\0ta", "contaId")]
    public async Task Incluir_IdentificacaoInvalida_IndicaOCampoSemLancar(string emissor, string conta, string campo)
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.Incluir(emissor: emissor, conta: conta);
        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be(campo);
    }

    [Fact]
    public async Task Incluir_SemInicioDaVigencia_RecusaOCampoObrigatorioJuntoComAsDemais()
    {
        Cenario cenario = new();
        cenario.Inscricoes.TemInscricaoEnviadaAsync(default!, default!, default, default).ReturnsForAnyArgs(true);
        Result<Guid> resultado = await cenario.Incluir(invalido: true, semInicio: true);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.InicioDaVigenciaObrigatorio,
            ComposicaoDaBancaErrorCodes.FuncaoIncompativel, ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso);
    }

    [Fact]
    public async Task Incluir_TitularidadeEFuncaoDesconhecidas_AcumulaAsDuasRecusasDeCampo()
    {
        Cenario cenario = new();
        cenario.Inscricoes.TemInscricaoEnviadaAsync(default!, default!, default, default).ReturnsForAnyArgs(true);
        Result<Guid> resultado = await cenario.Incluir(codigosDesconhecidos: true);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("titularidade", ComposicaoDaBancaErrorCodes.TitularidadeDesconhecida),
            ("funcao", ComposicaoDaBancaErrorCodes.FuncaoDesconhecida),
            (null, ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso));
    }

    [Fact]
    public async Task Incluir_CamposNulos_AcumulaRecusas()
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.Incluir(emissor: null, conta: null, semInicio: true, codigosDesconhecidos: true);
        resultado.Errors.Select(e => e.Field).Should().Equal("emissor", "contaId", "vigenteDe", "titularidade", "funcao");
    }

    [Fact]
    public async Task Incluir_CamposNulosSemAcesso_RecusaAntesDosCampos()
    {
        Cenario cenario = new();
        cenario.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await cenario.Incluir(emissor: null, conta: null, semInicio: true, codigosDesconhecidos: true);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
    }

    private sealed class Cenario
    {
        private readonly Guid _processo = Guid.NewGuid();
        public Guid Processo => _processo;
        private readonly Guid _fase = Guid.NewGuid();
        private readonly Guid _banca = Guid.NewGuid();
        private readonly IUnidadeDasBancasNaVersaoVigente _fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public IInscricaoDoSujeitoNoProcesso Inscricoes { get; } = Substitute.For<IInscricaoDoSujeitoNoProcesso>();
        public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
        public Cenario()
        {
            _fases.DaFaseAsync(_processo, _fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Repositorio.ObterParaAlterarComposicaoEmMontagemAsync(_processo, _fase, null, _banca, Arg.Any<CancellationToken>())
                .Returns(new ComposicaoDaBanca(_banca, [], []));
        }
        public Task<Unifesspa.UniPlus.Kernel.Results.Result<Guid>> Incluir(bool invalido = false, string? emissor = "emissor", string? conta = "conta", bool semInicio = false, bool codigosDesconhecidos = false)
        {
            DateTimeOffset inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new IntegrantesNaComposicaoHandler(AberturaDaComposicaoDeTeste.Montar(Acesso, _fases, Repositorio), Repositorio, Inscricoes, Unidade).Handle(
                new IncluirIntegranteNaComposicaoCommand(_processo, _fase, null, _banca, emissor, conta, null,
                    codigosDesconhecidos ? null : invalido ? TitularidadeNaBanca.Suplente : TitularidadeNaBanca.Titular,
                    codigosDesconhecidos ? null : invalido ? FuncaoNaBanca.Presidencia : FuncaoNaBanca.Integrante, semInicio ? null : inicio, invalido ? inicio : null), CancellationToken.None);
        }
    }
}
