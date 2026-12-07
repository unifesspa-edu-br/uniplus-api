namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

public sealed class CitacoesDaIdadeDoMembroTests
{
    private const string Nascimento = "DATA_NASCIMENTO_MEMBRO_FAMILIA";
    private const string Idade = "IDADE_MEMBRO_FAMILIA";
    private const string Maioridade = "MAIOR_IDADE_MEMBRO_FAMILIA";
    private readonly FaseCronograma _fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);

    [Theory]
    [InlineData(Idade)]
    [InlineData(Maioridade)]
    public void CampoDoGrupo_CitaIdadeComNascimentoPosterior_RecusaDadoPosterior(string citado)
    {
        GrupoDoGrafo grupo = Grupo("FAMILIA", 1, Campo("NOME", 1, citado), Campo(Nascimento, 2));

        Codigos(Coleta([], grupo)).Should().Contain(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void Nascimento_CitaIdadeDoProprioMembro_RecusaDadoPosterior()
    {
        GrupoDoGrafo grupo = Grupo("FAMILIA", 1, Campo(Nascimento, 1, Idade));

        Codigos(Coleta([], grupo)).Should().Contain(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void CampoDoGrupo_CitaIdadeComNascimentoAnterior_Aceita()
    {
        GrupoDoGrafo grupo = Grupo("FAMILIA", 1, Campo(Nascimento, 1), Campo("NOME", 2, Idade));

        Codigos(Coleta([], grupo)).Should().BeEmpty();
    }

    [Fact]
    public void ItemForaDoGrupo_CitaIdadeDoMembro_RecusaDadoNaoConhecido()
    {
        GrupoDoGrafo grupo = Grupo("FAMILIA", 1, Campo(Nascimento, 1));

        Codigos(Coleta([Campo("COTA", 2, Idade)], grupo)).Should().Equal(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void CampoDeOutroGrupo_CitaIdadeDoMembro_RecusaDadoNaoConhecido()
    {
        GrupoDoGrafo familia = Grupo("FAMILIA", 1, Campo(Nascimento, 1));
        GrupoDoGrafo outro = Grupo("OUTRO", 2, Campo("NOME", 1, Idade));

        Codigos(Coleta([], familia, outro)).Should().Equal(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void RegraDoProprioGrupo_CitaIdadeDoMembro_RecusaDadoNaoConhecido()
    {
        GrupoDoGrafo grupo = new("FAMILIA", 1, null, [Idade], [Campo(Nascimento, 1)]);

        Codigos(Coleta([], grupo)).Should().Contain(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    private ColetaDoFormulario Coleta(ItemDoGrafo[] itens, params GrupoDoGrafo[] grupos) =>
        new ColetaDoFormulario(ColetaDeTeste.Obrigatorio("INSCRICAO", _fase), itens, grupos, [], []).ComAsRegrasDoGrafo();

    private IEnumerable<string> Codigos(ColetaDoFormulario coleta)
    {
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [], DerivadosDoSistema.ComAsDoSistema([]));
        ConhecimentoDosDados conhecimento = new([coleta], catalogo, [_fase]);
        return ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Select(static erro => erro.Error.Code);
    }

    private static GrupoDoGrafo Grupo(string codigo, int ordem, params ItemDoGrafo[] campos) => new(codigo, ordem, null, [], campos);

    private static ItemDoGrafo Campo(string codigo, int ordem, params string[] citados) => new(codigo, ordem, null, citados);
}
