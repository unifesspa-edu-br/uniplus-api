namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

public sealed class DescricaoDosPressupostosTests
{
    private static readonly IReadOnlyDictionary<string, ApresentacaoDoDado> SemCatalogo = new Dictionary<string, ApresentacaoDoDado>();

    [Fact(DisplayName = "O dado perguntado por outro formulário traz a apresentação dele, sem de quais dados é calculado")]
    public void Descrever_DadoPerguntadoPorOutroFormulario_TrazAApresentacaoDele()
    {
        ValorSelecionavel preta = new("PRETA", "Preta", 0);
        DescricaoDosPressupostos descricao = new([Campo("COR_RACA", "Cor ou raça", TipoDeCampo.EscolhaUnica, valores: [preta])], SemCatalogo, []);

        IReadOnlyList<DadoPressuposto> pressupostos = descricao.Descrever(["COR_RACA"]);

        pressupostos.Should().BeEquivalentTo([new DadoPressuposto("COR_RACA", "Cor ou raça", CodigoComRotulo<TipoDeCampo>.De(TipoDeCampo.EscolhaUnica), null, [preta], null)], static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "O dado perguntado em campo de texto leva o formato do campo, com o código e o rótulo")]
    public void Descrever_CampoComFormato_LevaOFormatoDoCampo()
    {
        CodigoComRotulo<FormatoTexto> cpf = CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Cpf);
        DescricaoDosPressupostos descricao = new([Campo("CPF", "CPF", TipoDeCampo.Texto, formato: cpf)], SemCatalogo, []);

        DadoPressuposto pressuposto = descricao.Descrever(["CPF"]).Single();

        pressuposto.Formato.Should().NotBeNull();
        pressuposto.Formato!.Codigo.Should().Be("CPF");
        pressuposto.Formato.Rotulo.Should().Be(CatalogoDe<FormatoTexto>.Todos().Single(static c => c.Codigo == "CPF").Rotulo);
    }

    [Fact(DisplayName = "O dado sem formato no campo, e o que só está no catálogo, ficam sem formato")]
    public void Descrever_SemFormato_FicaNulo()
    {
        Dictionary<string, ApresentacaoDoDado> catalogo = new() { ["RENDA"] = new ApresentacaoDoDado("RENDA", "Renda per capita", TipoDeCampo.Numero) };
        DescricaoDosPressupostos descricao = new([Campo("NOME", "Nome", TipoDeCampo.Texto)], catalogo, []);

        descricao.Descrever(["NOME", "RENDA"]).Select(static p => p.Formato).Should().AllSatisfy(static f => f.Should().BeNull());
    }

    [Fact(DisplayName = "O dado que nenhum formulário pergunta traz só o rótulo e o tipo do catálogo")]
    public void Descrever_DadoSoNoCatalogo_TrazORotuloEOTipoDoCatalogo()
    {
        Dictionary<string, ApresentacaoDoDado> catalogo = new() { ["RENDA"] = new ApresentacaoDoDado("RENDA", "Renda per capita", TipoDeCampo.Numero) };
        DescricaoDosPressupostos descricao = new([], catalogo, []);

        IReadOnlyList<DadoPressuposto> pressupostos = descricao.Descrever(["RENDA", "DESCONHECIDO"]);

        pressupostos.Should().BeEquivalentTo([
            new DadoPressuposto("RENDA", "Renda per capita", CodigoComRotulo<TipoDeCampo>.De(TipoDeCampo.Numero), null, null, null),
            new DadoPressuposto("DESCONHECIDO", null, null, null, null, null)], static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "O dado calculado pelo sistema diz de quais dados é calculado")]
    public void Descrever_DadoCalculadoDoSistema_DizDeQuaisDadosECalculado()
    {
        DescricaoDosPressupostos descricao = new([], SemCatalogo, []);

        IReadOnlyList<DadoPressuposto> pressupostos = descricao.Descrever(["FAIXA_ETARIA"]);

        pressupostos.Should().BeEquivalentTo([new DadoPressuposto("FAIXA_ETARIA", null, null, null, null, ["DATA_NASCIMENTO"])], static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "O agregado sobre o grupo de outro formulário diz que é calculado do dado de membro que agrega")]
    public void Descrever_AgregadoSobreGrupo_DizDoDadoDeMembro()
    {
        DefinicaoAgregado agregado = new("RURAL_NA_FAMILIA", "FAMILIA", "TRABALHADOR_RURAL", OperacaoAgregado.Existe);
        DescricaoDosPressupostos descricao = new([], SemCatalogo, [agregado]);

        IReadOnlyList<DadoPressuposto> pressupostos = descricao.Descrever(["RURAL_NA_FAMILIA"]);

        pressupostos.Should().BeEquivalentTo([new DadoPressuposto("RURAL_NA_FAMILIA", null, null, null, null, ["TRABALHADOR_RURAL"])], static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "O dado perguntado por dois outros formulários vale pelo primeiro campo, na ordem dada")]
    public void Descrever_DadoPerguntadoDuasVezes_ValePeloPrimeiroCampo()
    {
        DescricaoDosPressupostos descricao = new(
            [Campo("COR_RACA", "Primeiro rótulo", TipoDeCampo.EscolhaUnica), Campo("COR_RACA", "Segundo rótulo", TipoDeCampo.Texto)], SemCatalogo, []);

        IReadOnlyList<DadoPressuposto> pressupostos = descricao.Descrever(["COR_RACA"]);

        pressupostos.Should().BeEquivalentTo([new DadoPressuposto("COR_RACA", "Primeiro rótulo", CodigoComRotulo<TipoDeCampo>.De(TipoDeCampo.EscolhaUnica), null, null, null)], static opcoes => opcoes.WithStrictOrdering());
    }

    private static CampoApresentado Campo(
        string dado, string rotulo, TipoDeCampo tipo, IReadOnlyList<ValorSelecionavel>? valores = null, CodigoComRotulo<FormatoTexto>? formato = null) =>
        new(dado, 0, null, new ApresentacaoDoCampoDto(rotulo, CodigoComRotulo<TipoDeCampo>.De(tipo), null, false), formato, valores);
}
