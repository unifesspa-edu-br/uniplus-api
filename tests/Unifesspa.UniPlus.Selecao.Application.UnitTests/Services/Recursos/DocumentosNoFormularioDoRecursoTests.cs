namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Quem recarrega a tela do recurso reencontra os arquivos que já enviou, tenha ou não apresentado o recurso.</summary>
public sealed class DocumentosNoFormularioDoRecursoTests
{
    private readonly CenarioDosDocumentosDoRecurso _cenario = new();

    [Fact(DisplayName = "O arquivo enviado por engano aparece no formulário antes da apresentação, é retirado e não entra no recurso")]
    public async Task AntesDeApresentar_MostraERetira()
    {
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao();
        DocumentoDoRecursoDto enviado = (await DoFormularioAsync()).Should().ContainSingle().Subject;
        (enviado.ArquivoId, enviado.Nome, enviado.NaVersaoAtual, enviado.PodeRetirar).Should().Be((arquivo.Id, "Laudo", false, true));

        (await _cenario.Retirar(enviado.ArquivoId)).Errors.Should().BeEmpty();
        await ApresentarAsync();

        (await DoFormularioAsync()).Should().BeEmpty();
        (await _cenario.Recurso.ObterRecurso()).Documentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois da apresentação, o formulário separa o arquivo que consta da versão do que ainda não entrou, como a consulta do recurso")]
    public async Task DepoisDeApresentar_IndicaOQueConstaDaVersao()
    {
        ArquivoDaApresentacao naVersao = await _cenario.Verificado();
        await ApresentarAsync();
        ArquivoDaApresentacao depois = await _cenario.EmVerificacao();

        IReadOnlyList<DocumentoDoRecursoDto> documentos = await DoFormularioAsync();

        documentos.Select(static d => (d.ArquivoId, d.NaVersaoAtual)).Should().Equal((naVersao.Id, true), (depois.Id, false));
        documentos.Should().Equal((await _cenario.Recurso.ObterRecurso()).Documentos);
    }

    private async Task<IReadOnlyList<DocumentoDoRecursoDto>> DoFormularioAsync() => (await _cenario.Recurso.ObterFormulario()).Value!.Documentos;

    private async Task ApresentarAsync() => (await _cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido())).Errors.Should().BeEmpty();
}
