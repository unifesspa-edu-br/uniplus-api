namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

public sealed class ResumoDoGrupoNaPublicacaoTests
{
    [Fact]
    public void Conferir_TermoCitaCampoDeMembro_Recusa()
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FormularioDeclarado formulario = ColetaDeTeste.Obrigatorio("INSCRICAO", fase);
        GrupoDoGrafo grupo = new("FAMILIA", 1, null, [], [new("RENDA", 0, null, [])]);
        ColetaDoFormulario coleta = new ColetaDoFormulario(formulario, [], [grupo], [], [new("TERMO", ["RENDA"])]).ComAsRegrasDoGrafo();
        ConhecimentoDosDados conhecimento = new([coleta], new CatalogoDosDadosCitados(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>>()), [fase]);

        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Select(static e => e.Error.Code)
            .Should().Equal(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Theory]
    [InlineData(0, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    [InlineData(2, null)]
    public void Conferir_CitacaoDeResumo_ExigeGrupoAnterior(int ordem, string? codigo)
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FormularioDeclarado formulario = ColetaDeTeste.Obrigatorio("INSCRICAO", fase);
        GrupoDoGrafo grupo = new("FAMILIA", 1, null, [], [new("RENDA", 0, null, [])]);
        ColetaDoFormulario coleta = new ColetaDoFormulario(formulario, [new("COTA", ordem, null, ["TOTAL"])], [grupo], [], []).ComAsRegrasDoGrafo();
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>> { ["TOTAL"] = ["RENDA"] });
        ConhecimentoDosDados conhecimento = new([coleta], catalogo, [fase]);

        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Select(static e => e.Error.Code).Should().Equal(codigo is null ? [] : [codigo]);
    }
}
