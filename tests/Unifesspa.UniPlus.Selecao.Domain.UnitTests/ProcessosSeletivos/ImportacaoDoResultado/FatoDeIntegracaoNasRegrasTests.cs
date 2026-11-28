namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

/// <summary>
/// O dado de integração externa não tem a imunidade da publicação e por isso a regra de formulário que o cita é
/// recusada (UNI-REQ-0089), diferentemente do dado que o arquivo da importação traz, que vale como resposta
/// (UNI-REQ-0144). O gatilho de exigência continua aceitando várias fontes (UNI-REQ-0084).
/// </summary>
public sealed class FatoDeIntegracaoNasRegrasTests
{
    private const string Integracao = "situacao_no_cadastro_externo";

    private readonly FaseCronograma _habilitacao = FaseDeTeste.Criar(5, "HABILITACAO");

    private ConhecimentoDosFatos Conhecimento(params ColetaDoFormulario[] coletas) =>
        new(
            coletas,
            new CatalogoDosFatosCitados(new Dictionary<string, string> { [Integracao] = "HABILITACAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>())
            {
                FatosDeIntegracao = [Integracao],
            },
            [_habilitacao]);

    [Fact(DisplayName = "A regra de campo que cita dado de integração externa é recusada pelo fato, mesmo conhecido na fase")]
    public void RegraDeCampo_CitaFatoDeIntegracao_Recusa()
    {
        FormularioDeclarado habilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
        ColetaDoFormulario coleta = new ColetaDoFormulario(habilitacao, [new ItemDoGrafo("carteira", 1, null, [Integracao])], [], [], []).ComAsRegrasDoGrafo();

        ConferenciaDasRegrasDosFormularios.Conferir(Conhecimento(coleta)).Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "formularios[0].itens[0].exibicao[0][0].codigoDoDado",
            Error = new { Code = GrafoFormularioErrorCodes.CitaFatoDeIntegracao },
        });
    }

    [Fact(DisplayName = "A exibição de seção que cita dado de integração externa também é recusada")]
    public void ExibicaoDeSecao_CitaFatoDeIntegracao_Recusa()
    {
        FormularioDeclarado habilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
        ColetaDoFormulario coleta = new ColetaDoFormulario(habilitacao, [], [], [new PaginaDoGrafo("DADOS", 1, [Integracao])], []).ComAsRegrasDoGrafo();

        ConferenciaDasRegrasDosFormularios.Conferir(Conhecimento(coleta)).Should().ContainSingle()
            .Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaFatoDeIntegracao);
    }

    [Fact(DisplayName = "O gatilho de exigência que cita dado de integração externa é aceito")]
    public void GatilhoDeExigencia_CitaFatoDeIntegracao_Aceita()
    {
        FormularioDeclarado habilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
        ConhecimentoDosFatos conhecimento = Conhecimento(ColetaDeTeste.Coleta(habilitacao, "carteira"));

        IReadOnlyList<FieldError> recusas = ConferenciaDosGatilhosDasExigencias.Conferir(
            conhecimento, [new GatilhoDaExigencia(
                0, habilitacao.Codigo, _habilitacao.Id, [CondicaoGatilho.Criar(0, Integracao, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!])]);

        recusas.Should().BeEmpty();
    }
}
