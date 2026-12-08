namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenarioDaObrigatoriedadeLegal;

public sealed class ObrigatoriedadeLegalRecusasAcumuladasTests
{
    private readonly CenarioDaObrigatoriedadeLegal _cenario = new();

    [Fact]
    public async Task Atualizar_RegraAusente_ComRecusasIndependentes_SomaAvisoAoFinal()
    {
        _cenario.TiposDeProcesso = Substitute.For<ITipoProcessoReader>();
        _cenario.Modalidades = LeitoresDeCadastroParaObrigatoriedadeLegal.ModalidadeReaderSem("AUSENTE");
        AtualizarObrigatoriedadeLegalCommand comando = ComandoDeAtualizar(Guid.Empty, new ModalidadesMinimas(["AUSENTE", "PRESENTE", "AUSENTE"])) with { Categoria = null };

        Result resultado = await _cenario.AtualizarAsync(comando);

        ConferirRecusasDaRegraAusente(resultado.Errors);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ExisteRegraCodigoAtivoAsync(default!, default, default);
    }

    private static void ConferirRecusasDaRegraAusente(IReadOnlyList<FieldError> erros) =>
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("categoria", "ObrigatoriedadeLegal.CategoriaInvalida"),
            ("tipoProcessoCodigo", "ObrigatoriedadeLegal.TipoProcessoNaoEncontradoOuInativo"),
            ("predicado.codigos[0]", "ObrigatoriedadeLegal.ModalidadeNaoEncontrada"),
            ("predicado.codigos[2]", "ObrigatoriedadeLegal.ModalidadeNaoEncontrada"),
            (null, "ObrigatoriedadeLegal.NaoEncontrada"));

    [Fact]
    public async Task Criar_CodigoDeModalidadeEmBranco_NaoConsultaOCodigo()
    {
        _cenario.Modalidades = Substitute.For<IModalidadeReader>();
        Result<Guid> resultado = await _cenario.CriarAsync(ComandoDeCriar(new ModalidadesMinimas([" "])));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("predicado.codigos[0]", "ObrigatoriedadeLegal.ModalidadesMinimasVazia"));
        await _cenario.Modalidades.DidNotReceiveWithAnyArgs().ObterVivaPorCodigoAsync(default!, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Gravar_ReferenciasAusentesECodigoRepetido_AcumulaRecusas(bool atualizar)
    {
        ObrigatoriedadeLegal regra = RegraGravada();
        _cenario.ComRegraGravada(regra);
        _cenario.TiposDeProcesso = Substitute.For<ITipoProcessoReader>();
        _cenario.Modalidades = Substitute.For<IModalidadeReader>();
        _cenario.TiposDeDocumento = Substitute.For<ITipoDocumentoReader>();
        _cenario.Repositorio.ExisteRegraCodigoAtivoAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(true);
        DocumentoObrigatorioParaModalidade predicado = new("AUSENTE", "AUSENTE");
        IReadOnlyList<FieldError> erros = atualizar
            ? (await _cenario.AtualizarAsync(ComandoDeAtualizar(regra.Id, predicado) with { Categoria = null })).Errors
            : (await _cenario.CriarAsync(ComandoDeCriar(predicado) with { Categoria = null })).Errors;

        ConferirRecusasDaRegraRepetida(erros);
        _cenario.Repositorio.DidNotReceive().Atualizar(Arg.Any<ObrigatoriedadeLegal>());
        regra.Predicado.Should().BeOfType<EtapaObrigatoria>();
    }

    private static void ConferirRecusasDaRegraRepetida(IReadOnlyList<FieldError> erros) =>
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("categoria", "ObrigatoriedadeLegal.CategoriaInvalida"),
            ("tipoProcessoCodigo", "ObrigatoriedadeLegal.TipoProcessoNaoEncontradoOuInativo"),
            ("predicado.modalidade", "ObrigatoriedadeLegal.ModalidadeNaoEncontrada"),
            ("predicado.tipoDocumento", "ObrigatoriedadeLegal.TipoDocumentoNaoEncontrado"),
            ("regraCodigo", "ObrigatoriedadeLegal.RegraCodigoDuplicada"));

}
