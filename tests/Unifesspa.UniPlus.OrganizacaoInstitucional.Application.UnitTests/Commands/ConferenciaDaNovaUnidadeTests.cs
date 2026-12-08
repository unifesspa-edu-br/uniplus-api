namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Unidades;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDaNovaUnidadeTests
{
    private readonly CadastroDeUnidadeSimulado _cadastro = new();

    private Task<Result<Unidade>> ConferirAsync(CriarUnidadeCommand command) =>
        _cadastro.Conferencia.ConferirNovaAsync(command, CancellationToken.None);

    [Fact(DisplayName = "Payload com nome ausente e slug inválido acumula os dois erros")]
    public async Task PayloadInvalido_AcumulaOsErros()
    {
        Result<Unidade> resultado = await ConferirAsync(
            CadastroDeUnidadeSimulado.Criacao() with { Nome = "", Slug = "SLUG-COM-MAIUSCULAS" });

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", UnidadeErrorCodes.NomeObrigatorio), ("slug", UnidadeErrorCodes.SlugFormatoInvalido));
    }

    [Theory(DisplayName = "Tipo ausente, desconhecido ou em outra grafia acumula TipoInvalido com o nome ausente")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("centro")]
    [InlineData("Centro")]
    [InlineData("3")]
    public async Task TipoQueNaoEhCodigo_AcumulaTipoInvalido(string? tipo)
    {
        Result<Unidade> resultado = await ConferirAsync(CadastroDeUnidadeSimulado.Criacao() with { Nome = "", Tipo = tipo });

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("tipo", UnidadeErrorCodes.TipoInvalido), ("nome", UnidadeErrorCodes.NomeObrigatorio));
    }

    [Theory(DisplayName = "Cada código de tipo cria a Unidade do tipo correspondente")]
    [InlineData("REITORIA", TipoUnidade.Reitoria)]
    [InlineData("PRO_REITORIA", TipoUnidade.ProReitoria)]
    [InlineData("OUTRO", TipoUnidade.Outro)]
    public async Task CodigoDeTipo_CriaAUnidadeDoTipo(string codigo, TipoUnidade esperado)
    {
        Result<Unidade> resultado = await ConferirAsync(CadastroDeUnidadeSimulado.Criacao() with { Tipo = codigo });

        resultado.Value!.Tipo.Should().Be(esperado);
    }

    [Fact(DisplayName = "Sem identificador em uso nem superior devolve a Unidade e consulta só os três identificadores")]
    public async Task SemConflito_DevolveAUnidadeEConsultaOsTresIdentificadores()
    {
        Result<Unidade> resultado = await ConferirAsync(CadastroDeUnidadeSimulado.Criacao());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Sigla.Should().Be("CEPS");
        await _cadastro.Unidades.Received(1).SlugExisteEntreVivosAsync(UnidadeDeTeste.SlugDoCeps, null, Arg.Any<CancellationToken>());
        await _cadastro.Unidades.Received(1).SiglaExisteEntreVivosAsync("CEPS", null, Arg.Any<CancellationToken>());
        await _cadastro.Unidades.Received(1).CodigoExisteEntreVivosAsync("0001", null, Arg.Any<CancellationToken>());
        await _cadastro.Unidades.DidNotReceive().ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Slug em uso recusa apenas o slug")]
    public async Task SlugEmUso_RecusaApenasOSlug()
    {
        _cadastro.SlugEmUso();

        Result<Unidade> resultado = await ConferirAsync(CadastroDeUnidadeSimulado.Criacao());

        resultado.Error!.Code.Should().Be(UnidadeErrorCodes.SlugJaExiste);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(("slug", UnidadeErrorCodes.SlugJaExiste));
    }

    [Fact(DisplayName = "Slug, sigla, código e superior inexistente são recusados juntos")]
    public async Task TudoEmUso_AcumulaRecusas()
    {
        _cadastro.SlugEmUso();
        _cadastro.SiglaEmUso();
        _cadastro.CodigoEmUso();

        Result<Unidade> resultado = await ConferirAsync(
            CadastroDeUnidadeSimulado.Criacao() with { UnidadeSuperiorId = Guid.NewGuid() });

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("unidadeSuperiorId", UnidadeErrorCodes.SuperiorNaoEncontrado), ("slug", UnidadeErrorCodes.SlugJaExiste),
            ("sigla", UnidadeErrorCodes.SiglaJaExiste), ("codigo", UnidadeErrorCodes.CodigoJaExiste));
    }

    [Fact(DisplayName = "Sigla e código em uso recusam a sigla antes do código")]
    public async Task SiglaECodigoEmUso_RecusaASiglaAntes()
    {
        _cadastro.SiglaEmUso();
        _cadastro.CodigoEmUso();

        Result<Unidade> resultado = await ConferirAsync(CadastroDeUnidadeSimulado.Criacao());

        resultado.Error!.Code.Should().Be(UnidadeErrorCodes.SiglaJaExiste);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sigla", UnidadeErrorCodes.SiglaJaExiste), ("codigo", UnidadeErrorCodes.CodigoJaExiste));
    }

    [Fact(DisplayName = "Só o código em uso recusa CodigoJaExiste")]
    public async Task SoCodigoEmUso_RecusaOCodigo()
    {
        _cadastro.CodigoEmUso();

        Result<Unidade> resultado = await ConferirAsync(CadastroDeUnidadeSimulado.Criacao());

        resultado.Error!.Code.Should().Be(UnidadeErrorCodes.CodigoJaExiste);
        resultado.Errors.Should().ContainSingle(e => e.Field == "codigo" && e.Error.Code == UnidadeErrorCodes.CodigoJaExiste);
    }

    [Fact(DisplayName = "Superior inexistente recusa SuperiorNaoEncontrado")]
    public async Task SuperiorInexistente_Recusa()
    {
        Guid superiorId = Guid.NewGuid();
        _cadastro.Unidades.ObterPorIdAsync(superiorId, Arg.Any<CancellationToken>()).Returns((Unidade?)null);

        Result<Unidade> resultado = await ConferirAsync(
            CadastroDeUnidadeSimulado.Criacao() with { UnidadeSuperiorId = superiorId });

        resultado.Error!.Code.Should().Be(UnidadeErrorCodes.SuperiorNaoEncontrado);
    }

    [Fact(DisplayName = "Superior existente é aceito na criação sem verificar a descendência")]
    public async Task SuperiorExistente_AceitoSemVerificarDescendencia()
    {
        Guid superiorId = _cadastro.SuperiorExistente();

        Result<Unidade> resultado = await ConferirAsync(
            CadastroDeUnidadeSimulado.Criacao() with { UnidadeSuperiorId = superiorId });

        resultado.IsSuccess.Should().BeTrue();
        await _cadastro.Unidades.DidNotReceive().EhDescendenteAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Identificador em uso e superior inexistente acumulam recusas")]
    public async Task IdentificadorEmUso_AcumulaRecusaDoSuperior()
    {
        _cadastro.SlugEmUso();

        Result<Unidade> resultado = await ConferirAsync(
            CadastroDeUnidadeSimulado.Criacao() with { UnidadeSuperiorId = Guid.NewGuid() });

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("unidadeSuperiorId", UnidadeErrorCodes.SuperiorNaoEncontrado), ("slug", UnidadeErrorCodes.SlugJaExiste));
    }
}
