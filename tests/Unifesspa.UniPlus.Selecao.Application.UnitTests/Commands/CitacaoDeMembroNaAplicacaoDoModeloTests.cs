namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class CitacaoDeMembroNaAplicacaoDoModeloTests
{
    [Fact]
    public async Task Aplicar_DocumentoCitaCampoDeMembro_Recusa()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.DeclararAtendimentoEspecializado();
        CondicaoPrecondicaoInput condicao = new("DECLARA_IRPF_MEMBRO_FAMILIA", "IGUAL", JsonSerializer.SerializeToElement(true));
        DocumentoExigidoDoModeloInput documento = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with { Quando = [[condicao]] };
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0));
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, [], grupos: [grupo],
            documentos: ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(documento));

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain("PredicadoDnf.DadoNaoColetadoPeloProcesso");
    }

    [Fact]
    public async Task Aplicar_TermoCitaCampoDeMembro_Recusa()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModeloFormularioView modelo = ModalidadeNaAplicacaoDoModeloDeTeste.ModeloNaPosicao(cenario, "termo", ["AC"]);
        TermoExigidoInput termo = modelo.Conteudo.Termos![0];
        CondicaoPrecondicaoInput condicao = new("DECLARA_IRPF_MEMBRO_FAMILIA", "IGUAL", JsonSerializer.SerializeToElement(true));
        termo = termo with { Regras = termo.Regras! with { Exibicao = [[condicao]] } };
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0));
        modelo = modelo with { Conteudo = modelo.Conteudo with { Termos = [termo], Grupos = [grupo] } };

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static e => e.Error.Code).Should().Equal("GrafoFormulario.CitaDadoDeMembroForaDoGrupo");
    }
}
