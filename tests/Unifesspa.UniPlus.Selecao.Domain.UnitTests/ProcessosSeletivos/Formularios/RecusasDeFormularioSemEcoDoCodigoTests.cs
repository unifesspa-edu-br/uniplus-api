namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

/// <summary>
/// As recusas de formulário que o processo não tem descrevem a regra e não repetem o código informado.
/// O código de erro, o campo e a ordem das recusas continuam os mesmos.
/// </summary>
public sealed class RecusasDeFormularioSemEcoDoCodigoTests
{
    private const string CodigoInexistente = "COMPLEMENTAR_X";
    private const string CodigoForaDoFormato = "fora-do-formato-zq";

    [Fact(DisplayName = "Aplicar o modelo a formulário que o processo não tem recusa sem repetir o código e mantém o campo")]
    public void AplicarModelo_FormularioInexistente_NaoRepeteOCodigo()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        CopiaDeModeloDeFormulario copia = new(
            CodigoDoFormulario.Criar(CodigoInexistente).Value!, new("Formulário", FormularioDeTeste.Paginas(), [Item("A", 0)], [], []), [],
            new ModeloDeOrigem(Guid.CreateVersion7(), "MODELO", "Modelo"))
        { CatalogoDosDados = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio };

        Result resultado = processo.AplicarModeloDeFormulario(copia);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("formularioCodigo");
        recusa.Error.Code.Should().Be(FormularioProcessoErrorCodes.FormularioInexistente);
        recusa.Error.Message.Should().NotContain(CodigoInexistente);
    }

    [Fact(DisplayName = "Gravar itens em formulário que o processo não tem recusa sem repetir o código")]
    public void DefinirItens_FormularioInexistente_NaoRepeteOCodigo() =>
        ConferirNaoEncontrado(ProcessoConformeFactory.Criar().DefinirDadosColetados(
            CodigoDoFormulario.Criar(CodigoInexistente).Value!, [Item("A", 0)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio));

    [Fact(DisplayName = "Gravar termos em formulário que o processo não tem recusa sem repetir o código")]
    public void DefinirTermos_FormularioInexistente_NaoRepeteOCodigo() =>
        ConferirNaoEncontrado(ProcessoConformeFactory.Criar().DefinirTermosDoFormulario(
            CodigoDoFormulario.Criar(CodigoInexistente).Value!, [Termo("DECLARACAO")], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio));

    [Fact(DisplayName = "Remover formulário que o processo não tem recusa sem repetir o código")]
    public void RemoverFormulario_FormularioInexistente_NaoRepeteOCodigo() =>
        ConferirNaoEncontrado(ProcessoConformeFactory.Criar().RemoverFormulario(CodigoDoFormulario.Criar(CodigoInexistente).Value!, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio));

    [Fact(DisplayName = "O código do caminho fora do formato é recusado como formulário não encontrado, sem repetir o texto recebido")]
    public void CodigoDoCaminho_ForaDoFormato_NaoRepeteOTexto()
    {
        Result<CodigoDoFormulario> resultado = RegrasDosFormularios.CodigoDoCaminho(CodigoForaDoFormato);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
        resultado.Error.Message.Should().NotContain(CodigoForaDoFormato).And.Be("O processo não tem o formulário informado.");
    }

    private static void ConferirNaoEncontrado(Result resultado)
    {
        resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
        resultado.Error.Message.Should().NotContain(CodigoInexistente);
    }
}
