namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

public sealed class PublicacaoDeFormularioSemFaseTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_FaseAusenteOuForaDoCronograma_NaoRecusaCitacao(bool faseForaDoCronograma)
    {
        Guid? fase = faseForaDoCronograma ? Guid.Parse("42d00da0-6a67-4e6d-9c35-7f00738dcd99") : null;
        FormularioDeclarado formulario = new(CodigoDoFormulario.Criar("INSCRICAO").Value!, fase, Obrigatorio: true);
        ColetaDoFormulario coleta = new ColetaDoFormulario(
            formulario, [new ItemDoGrafo("CAMPO", 1, null, ["DESCONHECIDO"])], [], [], []).ComAsRegrasDoGrafo();
        ConhecimentoDosDados conhecimento = new([coleta], CatalogoDosDadosCitados.Vazio, []);

        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Should().BeEmpty();
    }
}
