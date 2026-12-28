namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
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
    public async Task Incluir_AcessoNegadoComPessoaDesconhecida_RecusaPeloAcessoSemLer()
    {
        Cenario cenario = new();
        cenario.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await cenario.IncluirEscolhida(Guid.NewGuid());
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Incluir_PessoaForaDasPortariasEVigenciaInvalida_SomaAsDuasRecusasSemConsultarInscricao()
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.IncluirEscolhida(Guid.NewGuid(), invalido: true);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaNaoEncontrada,
            ComposicaoDaBancaErrorCodes.FuncaoIncompativel, ComposicaoDaBancaErrorCodes.VigenciaInvalida);
        resultado.Errors[0].Field.Should().Be("pessoaDaPortariaId");
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TemInscricaoEnviadaAsync(default!, default!, default, default);
        cenario.Repositorio.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Theory]
    [InlineData(SituacaoDoArquivoDoCandidato.Pendente, PortariaErrorCodes.TermoAusente)]
    [InlineData(SituacaoDoArquivoDoCandidato.EmVerificacao, PortariaErrorCodes.TermoEmVerificacao)]
    [InlineData(SituacaoDoArquivoDoCandidato.Recusado, PortariaErrorCodes.TermoRecusado)]
    public async Task Incluir_TermoNaoVerificado_Recusa(SituacaoDoArquivoDoCandidato termo, string codigo)
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.Incluir(termo: termo);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        cenario.Repositorio.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Incluir_SemPessoaEscolhida_RecusaNoCampoDaEscolha()
    {
        Cenario cenario = new();
        Result<Guid> resultado = await cenario.IncluirEscolhida(null);
        resultado.Errors.Select(e => (e.Field, e.Error.Code))
            .Should().Equal(("pessoaDaPortariaId", PortariaErrorCodes.PessoaNaoEscolhida));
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
        Result<Guid> resultado = await cenario.IncluirEscolhida(null, semInicio: true, codigosDesconhecidos: true);
        resultado.Errors.Select(e => e.Field).Should().Equal("pessoaDaPortariaId", "vigenteDe", "titularidade", "funcao");
    }

    [Fact]
    public async Task Incluir_CamposNulosSemAcesso_RecusaAntesDosCampos()
    {
        Cenario cenario = new();
        cenario.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await cenario.IncluirEscolhida(null, semInicio: true, codigosDesconhecidos: true);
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
        private readonly PortariasDeTeste _portarias = new();
        public Cenario()
        {
            _fases.DaFaseAsync(_processo, _fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Repositorio.ObterParaAlterarComposicaoEmMontagemAsync(_processo, _fase, null, _banca, Arg.Any<CancellationToken>())
                .Returns(new ComposicaoDaBanca(_banca, [], []));
        }
        /// <summary>Escolhe para a banca a pessoa da conta, posta numa portaria com o termo na situação informada.</summary>
        public Task<Unifesspa.UniPlus.Kernel.Results.Result<Guid>> Incluir(bool invalido = false, string conta = "conta",
            string emissor = "emissor", bool semInicio = false, bool codigosDesconhecidos = false,
            SituacaoDoArquivoDoCandidato termo = SituacaoDoArquivoDoCandidato.Verificado) =>
            IncluirEscolhida(_portarias.ComPessoa(_processo, conta, [Guid.NewGuid()], termo, emissor).Pessoa.Id,
                invalido, semInicio, codigosDesconhecidos);

        public Task<Unifesspa.UniPlus.Kernel.Results.Result<Guid>> IncluirEscolhida(
            Guid? pessoaDaPortaria, bool invalido = false, bool semInicio = false, bool codigosDesconhecidos = false)
        {
            DateTimeOffset inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            IncluirIntegranteNaComposicaoCommand comando = new(_processo, _fase, null, _banca, pessoaDaPortaria,
                codigosDesconhecidos ? null : invalido ? TitularidadeNaBanca.Suplente : TitularidadeNaBanca.Titular,
                codigosDesconhecidos ? null : invalido ? FuncaoNaBanca.Presidencia : FuncaoNaBanca.Integrante,
                semInicio ? null : inicio, invalido ? inicio : null);

            return new IntegrantesNaComposicaoHandler(AberturaDaComposicaoDeTeste.Montar(Acesso, _fases, Repositorio), Repositorio,
                Inscricoes, AberturaDaComposicaoDeTeste.LeituraSemDados(), _portarias.Escolhas, Unidade)
                .Handle(comando, CancellationToken.None);
        }
    }
}
