namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

/// <summary>
/// A exigência que cita um modelo de documento o resolve entre os modelos enviados ao dono do documento: o confirmado vira a cópia que a
/// exigência guarda; o inexistente, o de outro dono e o não confirmado recusam a exigência no campo do modelo, na posição que o documento
/// enviou e sem repetir o identificador.
/// </summary>
public sealed class LeituraDoModeloDaExigenciaTests
{
    private readonly FakeTimeProvider _relogio = new();
    private readonly Guid _dono = Guid.CreateVersion7();

    private ModeloDeDocumento Pendente(Guid? dono = null) =>
        ModeloDeDocumento.IniciarPendente(dono ?? _dono, "Declaração", "ODT", _relogio, TimeSpan.FromMinutes(15)).Value!;

    private ModeloDeDocumento Confirmado(Guid? dono = null)
    {
        ModeloDeDocumento modelo = Pendente(dono);
        modelo.Confirmar(2048, new string('a', 64), _relogio).IsSuccess.Should().BeTrue();
        return modelo;
    }

    private static string PontoDoModelo(int posicao) => $"/documentosExigidos/exigencias/{posicao}/modeloId";

    private static Dictionary<Guid, ModeloDeDocumento> Enviados(params ModeloDeDocumento[] modelos) => modelos.ToDictionary(static modelo => modelo.Id);

    [Fact(DisplayName = "O modelo confirmado enviado ao dono vira a cópia que a exigência guarda, com o nome, o formato e o hash")]
    public void ModeloConfirmado_ViraACopiaDaExigencia()
    {
        ModeloDeDocumento modelo = Confirmado();

        ExigenciasLidas lidas = Ler([Exigencia(0, "identidade") with { ModeloId = modelo.Id }], Enviados(modelo));

        ModeloDaExigenciaCopiado(lidas).Should().BeEquivalentTo(new { ModeloId = modelo.Id, modelo.NomeArquivo, modelo.Formato, HashSha256 = new string('a', 64) });
        Causas(lidas).Should().BeEmpty();
    }

    [Fact(DisplayName = "A exigência sem modelo citado não guarda modelo e não tem causa")]
    public void SemModeloCitado_NaoGuardaModelo()
    {
        ExigenciasLidas lidas = Ler([Exigencia(0, "identidade")], Enviados(Confirmado()));

        lidas.Exigencias.DocumentosExigidos.Single().Modelo.Should().BeNull();
        Causas(lidas).Should().BeEmpty();
    }

    [Fact(DisplayName = "O modelo inexistente recusa a exigência no campo do modelo, e a mensagem não traz o identificador")]
    public void ModeloInexistente_RecusaAExigenciaSemCitarOIdentificador()
    {
        Guid citado = Guid.CreateVersion7();

        ExigenciasLidas lidas = Ler([Exigencia(0, "identidade") with { ModeloId = citado }], Enviados());

        lidas.Exigencias.DocumentosExigidos.Should().BeEmpty();
        Causas(lidas).Should().Equal((PontoDoModelo(0), ModeloDaExigenciaErrorCodes.ModeloNaoEncontrado));
        Mensagens(lidas).Should().NotContain(mensagem => mensagem.Contains(citado.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "O modelo confirmado de outro dono, que não está entre os enviados ao dono, é recusado como inexistente, sem revelar que existe")]
    public void ModeloConfirmadoDeOutroDono_ERecusadoComoInexistente()
    {
        ModeloDeDocumento doDono = Confirmado();
        ModeloDeDocumento deOutro = Confirmado(Guid.CreateVersion7());

        ExigenciasLidas lidas = Ler(
            [Exigencia(0, "a") with { ModeloId = doDono.Id }, Exigencia(1, "b") with { ModeloId = deOutro.Id }], Enviados(doDono));

        lidas.Exigencias.DocumentosExigidos.Select(static documento => documento.Chave.Valor).Should().Equal("a");
        Causas(lidas).Should().Equal((PontoDoModelo(1), ModeloDaExigenciaErrorCodes.ModeloNaoEncontrado));
        Mensagens(lidas).Should().NotContain(mensagem => mensagem.Contains(deOutro.Id.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "O modelo ainda não confirmado recusa a exigência com a causa de modelo não confirmado, sem o identificador")]
    public void ModeloNaoConfirmado_RecusaAExigencia()
    {
        ModeloDeDocumento pendente = Pendente();

        ExigenciasLidas lidas = Ler([Exigencia(0, "identidade") with { ModeloId = pendente.Id }], Enviados(pendente));

        lidas.Exigencias.DocumentosExigidos.Should().BeEmpty();
        Causas(lidas).Should().Equal((PontoDoModelo(0), ModeloDeDocumentoErrorCodes.NaoConfirmado));
        Mensagens(lidas).Should().NotContain(mensagem => mensagem.Contains(pendente.Id.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "A causa do modelo aponta a posição enviada, ainda que uma exigência anterior tenha saído da lista")]
    public void ExigenciaAnteriorRecusada_CausaDoModeloApontaAPosicaoEnviada()
    {
        ModeloDeDocumento confirmado = Confirmado();

        ExigenciasLidas lidas = Ler(PrimeiraRecusadaESegundaComModeloAusente(confirmado), Enviados(confirmado));

        lidas.Exigencias.DocumentosExigidos.Select(static documento => documento.Chave.Valor).Should().Equal("b");
        Causas(lidas).Should().Equal(
            ("/documentosExigidos/exigencias/0/tipoDocumentoCodigo", ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado),
            (PontoDoModelo(2), ModeloDaExigenciaErrorCodes.ModeloNaoEncontrado));
    }

    private static ExigenciaNoDocumento[] PrimeiraRecusadaESegundaComModeloAusente(ModeloDeDocumento confirmado) =>
    [
        Exigencia(0, "a", tipo: "TIPO-DIGITADO"),
        Exigencia(1, "b") with { ModeloId = confirmado.Id },
        Exigencia(2, "c") with { ModeloId = Guid.CreateVersion7() },
    ];

    [Fact(DisplayName = "O modelo recusado acumula com as demais recusas da mesma exigência, sem esconder nenhuma")]
    public void ModeloRecusado_AcumulaComOutrasRecusas()
    {
        ExigenciasLidas lidas = Ler([Exigencia(0, "a", tipo: "TIPO-DIGITADO") with { ModeloId = Guid.CreateVersion7() }], Enviados());

        Causas(lidas).Select(static causa => causa.Ponteiro).Should().Equal(
            "/documentosExigidos/exigencias/0/tipoDocumentoCodigo",
            PontoDoModelo(0));
    }

    [Theory(DisplayName = "A exigência sem fase, sem tipo de documento ou sem formulário é recusada no campo que falta, e só nele")]
    [InlineData("faseChave", CodigosDeValidacao.Obrigatorio)]
    [InlineData("tipoDocumentoCodigo", CodigosDeValidacao.Obrigatorio)]
    [InlineData("formularioCodigo", CodigoDoFormularioErrorCodes.Obrigatorio)]
    public void ExigenciaSemFaseTipoOuFormulario_RecusaOCampoQueFalta(string campo, string codigo)
    {
        ExigenciasLidas lidas = Ler(SemOCampo(Exigencia(0, "a"), campo));

        lidas.Exigencias.DocumentosExigidos.Should().BeEmpty();
        Causas(lidas).Should().Equal(($"/documentosExigidos/exigencias/0/{campo}", codigo));
    }

    private static ExigenciaNoDocumento SemOCampo(ExigenciaNoDocumento completa, string campo) => campo switch
    {
        "faseChave" => completa with { FaseChave = null },
        "tipoDocumentoCodigo" => completa with { TipoDocumentoCodigo = null },
        _ => completa with { FormularioCodigo = null },
    };

    private static ModeloDaExigencia? ModeloDaExigenciaCopiado(ExigenciasLidas lidas) =>
        lidas.Exigencias.DocumentosExigidos.Single().Modelo;
}
