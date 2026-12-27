namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>
/// O preliminar publicado com recurso previsto e sem prazo registrado impede o definitivo até que um preliminar posterior grave
/// o prazo. O que estava previsto é o da versão vigente na data da publicação.
/// </summary>
public sealed class PrazoNaoRegistradoAntesDoDefinitivoTests
{
    private const string NaoRegistrado =
        "O edital prevê recurso contra o resultado preliminar, mas o prazo não foi registrado quando ele foi publicado. "
        + "Para continuar, retifique o edital pedindo novo resultado preliminar e publique esse resultado. "
        + "O definitivo poderá sair depois do novo prazo de recurso e dos julgamentos.";

    private static readonly DateOnly AnoInteiro = new(2027, 12, 31);
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Fact(DisplayName = "Preliminar publicado sem prazo registrado: a publicação e a lista recusam o definitivo com o código e o texto que manda retificar o edital")]
    public async Task PrevistoESemPrazo_Recusa()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Publicado(Materia, preliminar.Id);

        await ConferirRecusa(definitivo);
    }

    [Fact(DisplayName = "O recurso acrescentado depois da publicação, sem novo resultado, não impede o definitivo")]
    public async Task RecursoAcrescentadoDepois_NaoImpede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso publicado = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.VersaoNaDataDe(publicado, _cenario.Recursos.FaseSemRecurso(preliminar, definitivo));

        await ConferirAceite(definitivo);
    }

    [Fact(DisplayName = "O recurso retirado depois continua impedindo, e o item é achado mesmo com outro Id na versão antiga")]
    public async Task RecursoRetiradoDepois_ImpedePeloItemDaVersaoAntiga()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma(_cenario.Recursos.FaseSemRecurso(preliminar, definitivo));
        (ProdutoDaFase antigo, ProdutoDaFase definitivoAntigo) = Par();
        _cenario.Recursos.VersaoNaDataDe(_cenario.Publicado(Materia, preliminar.Id), _cenario.Recursos.FaseComRecurso(antigo, definitivoAntigo));

        antigo.Id.Should().NotBe(preliminar.Id);
        await ConferirRecusa(definitivo);
    }

    [Fact(DisplayName = "O item que a versão da data não declara conta como prazo não registrado")]
    public async Task ItemAusenteNaVersaoDaData_Impede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        (ProdutoDaFase outro, ProdutoDaFase outroDefinitivo) = Par();
        _cenario.Recursos.VersaoNaDataDe(_cenario.Publicado(Materia, preliminar.Id), CenarioDosRecursosContraOsItens.FaseDeOutraOrigem(outro, outroDefinitivo));

        await ConferirRecusa(definitivo);
    }

    [Fact(DisplayName = "O preliminar do ciclo novo com prazo encerrado libera o definitivo, apesar do ciclo anterior sem prazo")]
    public async Task CicloNovoComPrazo_Libera()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id, 2, primeiro), Agora);

        await ConferirAceite(definitivo);
    }

    [Fact(DisplayName = "O ciclo novo também sem prazo continua impedindo o definitivo")]
    public async Task CicloNovoSemPrazo_Impede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Publicado(Materia, preliminar.Id, 2, primeiro);

        await ConferirRecusa(definitivo);
    }

    [Fact(DisplayName = "Prazo não registrado aparece antes do recurso sem julgamento")]
    public async Task PrazoNaoRegistradoERecursoPendente_SaemNessaOrdem()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(primeiro, Agora), 1);
        _cenario.Publicado(Materia, preliminar.Id, 2, primeiro);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado, AtoDoProcessoErrorCodes.RecursosSemJulgamento);
        recusas[0].Error.Message.Should().Be(NaoRegistrado);
    }

    [Fact(DisplayName = "A versão da data que não se lê devolve o erro da leitura na publicação e na lista")]
    public async Task VersaoDaDataIlegivel_DevolveOErro()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        VersaoConfiguracao antiga = _cenario.Recursos.VersaoNaDataDe(
            _cenario.Publicado(Materia, preliminar.Id), _cenario.Recursos.FaseSemRecurso(preliminar, definitivo));
        DomainError erro = new("Envelope.Ilegivel", "A versão não se lê.");
        _cenario.Codecs.Reidratar(antiga).Returns(Result<EnvelopeReidratado>.Failure(erro));

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Should().ContainSingle().Which.Error.Should().Be(erro);
        (await _cenario.Recursos.Listar()).Error.Should().Be(erro);
    }

    [Fact(DisplayName = "Com o definitivo já publicado, a versão antiga do preliminar não é lida")]
    public async Task DefinitivoPublicado_NaoLeVersaoAntiga()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso publicado = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Publicado(Materia, definitivo.Id);

        (await _cenario.Recursos.Listar()).IsSuccess.Should().BeTrue();

        await _cenario.Processos.DidNotReceive().ObterVersaoVigenteAsync(_cenario.ProcessoId, publicado.PublicadoEm, Arg.Any<CancellationToken>());
    }

    private async Task ConferirRecusa(ProdutoDaFase definitivo)
    {
        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));
        ProdutoPrevistoDto item = await _cenario.Recursos.ItemNaLista(definitivo.Id);

        FieldError recusa = recusas.Should().ContainSingle().Subject;
        (recusa.Field, recusa.Error.Code, recusa.Error.Message).Should()
            .Be((null, AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado, NaoRegistrado));
        (item.Impedimento!.Motivo.Codigo, item.Impedimento.Mensagem).Should().Be(("PRAZO_DE_RECURSO_NAO_REGISTRADO", NaoRegistrado));
    }

    private async Task ConferirAceite(ProdutoDaFase definitivo)
    {
        (await _cenario.Recursos.ItemNaLista(definitivo.Id)).PodePublicar.Should().BeTrue();

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(definitivo.Id));

        resposta.IsSuccess.Should().BeTrue();
    }
}
