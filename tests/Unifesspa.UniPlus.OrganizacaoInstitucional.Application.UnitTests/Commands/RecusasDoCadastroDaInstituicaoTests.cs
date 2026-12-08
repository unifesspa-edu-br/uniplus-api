namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Instituicoes;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasDoCadastroDaInstituicaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 6, 22, 17, 10, 0, TimeSpan.Zero);
    private readonly IInstituicaoRepository _instituicoes = Substitute.For<IInstituicaoRepository>();
    private readonly IUnidadeRepository _unidades = Substitute.For<IUnidadeRepository>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Criar_DeclaracaoInvalidaEInstituicaoExistente_AcumulaRaiz(bool raizExiste)
    {
        Guid raizId = Guid.NewGuid();
        _instituicoes.ExisteAlgumaVivaAsync(Arg.Any<CancellationToken>()).Returns(true);
        if (raizExiste)
            _unidades.ObterPorIdParaLeituraAsync(raizId, Arg.Any<CancellationToken>())
                .Returns(ComandosDeInstituicaoDeTeste.UnidadeDoTipo(TipoUnidade.Centro));
        CriarInstituicaoCommand command = ComandosDeInstituicaoDeTeste.Criacao(raizId) with { Nome = "" };

        Result<Instituicao> resultado = await Conferencia().ConferirNovaAsync(command, Agora, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", InstituicaoErrorCodes.NomeObrigatorio),
            ("unidadeRaizId", raizExiste ? InstituicaoErrorCodes.UnidadeRaizNaoEhReitoria : InstituicaoErrorCodes.UnidadeRaizNaoEncontrada),
            (null, InstituicaoErrorCodes.JaExisteInstituicaoViva));
    }

    [Fact]
    public async Task Criar_DeclaracaoValidaEInstituicaoExistente_AcumulaRaizNaoReitoria()
    {
        Guid raizId = Guid.NewGuid();
        _instituicoes.ExisteAlgumaVivaAsync(Arg.Any<CancellationToken>()).Returns(true);
        _unidades.ObterPorIdParaLeituraAsync(raizId, Arg.Any<CancellationToken>())
            .Returns(ComandosDeInstituicaoDeTeste.UnidadeDoTipo(TipoUnidade.Centro));

        Result<Instituicao> resultado = await Conferencia().ConferirNovaAsync(
            ComandosDeInstituicaoDeTeste.Criacao(raizId), Agora, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("unidadeRaizId", InstituicaoErrorCodes.UnidadeRaizNaoEhReitoria),
            (null, InstituicaoErrorCodes.JaExisteInstituicaoViva));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Criar_SemRaiz_NaoConsultaUnidade(bool instituicaoExiste)
    {
        _instituicoes.ExisteAlgumaVivaAsync(Arg.Any<CancellationToken>()).Returns(instituicaoExiste);
        CriarInstituicaoCommand command = ComandosDeInstituicaoDeTeste.Criacao() with { Nome = "" };

        Result<Instituicao> resultado = await Conferencia().ConferirNovaAsync(command, Agora, CancellationToken.None);

        string[] codigos = instituicaoExiste
            ? [InstituicaoErrorCodes.NomeObrigatorio, InstituicaoErrorCodes.JaExisteInstituicaoViva]
            : [InstituicaoErrorCodes.NomeObrigatorio];
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(codigos);
        await _unidades.DidNotReceive().ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Atualizar_DeclaracaoInvalidaERaizInexistente_AcumulaRecusas()
    {
        Instituicao instituicao = InstituicaoDeTeste.Criar().Value!;
        _instituicoes.ObterPorIdAsync(instituicao.Id, Arg.Any<CancellationToken>()).Returns(instituicao);
        AtualizarInstituicaoCommand command = ComandosDeInstituicaoDeTeste.Atualizacao(instituicao.Id, Guid.NewGuid()) with { Nome = "" };

        Result<Instituicao> resultado = await Conferencia().ConferirAtualizacaoAsync(command, Agora, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", InstituicaoErrorCodes.NomeObrigatorio), ("unidadeRaizId", InstituicaoErrorCodes.UnidadeRaizNaoEncontrada));
    }

    private ConferenciaDoCadastroDaInstituicao Conferencia() => new(_instituicoes, _unidades);
}
