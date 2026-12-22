namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>O exemplo publicado do contrato, com formulário, cálculos, divulgação e taxa, é lido sem perder parte.</summary>
public sealed class ExemploDeReferenciaDaColetaLidoTests
{
    private static DeclaracoesDoDocumento Lidas()
    {
        string caminho = Path.Join(AppContext.BaseDirectory, "Contratos", "selecao-configuracao", "exemplos", "inscricao-pelo-sistema.json");

        return DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(File.ReadAllText(caminho))!.AsObject());
    }

    [Fact(DisplayName = "O formulário do exemplo mantém as páginas, os itens e o termo na posição escrita")]
    public void Formulario_DoExemplo_NaoPerdeParte()
    {
        FormularioNoDocumento formulario = Lidas().Formularios.Single(static f => f.Codigo == "INSCRICAO");

        (formulario.Codigo, formulario.FaseChave).Should().Be(("INSCRICAO", "fase_inscricao"));
        formulario.Paginas.Select(static p => p.Codigo).Should().Equal("DADOS_PESSOAIS", "DADOS_SOCIOECONOMICOS", "REVISAO_E_ACEITE");
        formulario.Itens.Select(static i => i.CodigoDoDado).Should().Equal("EDICOES_DO_ENEM", "RENDA_PER_CAPITA", "DATA_DE_NASCIMENTO");
        formulario.Itens[1].Restricoes.Single().Tipo.Should().Be("FAIXA_NUMERICA");
        formulario.Itens[2].Restricoes.Single().DataMaxima.Should().Be(new LimiteDeDataNoDocumento("ENVIO", null, -10, 0));
        formulario.Termos.Single().TermoCodigo.Should().Be("TERMO_DE_CONSENTIMENTO_LGPD");
    }

    [Fact(DisplayName = "O grupo do exemplo mantém os subitens")]
    public void Grupo_DoExemplo_MantemOsSubitens() =>
        Lidas().Formularios.Single(static f => f.Codigo == "INSCRICAO").Grupos.Single().Subitens.Select(static s => s.CodigoDoDado)
            .Should().Equal("NOME_DO_MEMBRO_DA_FAMILIA", "PARENTESCO_MEMBRO_FAMILIA");

    [Fact(DisplayName = "Os cálculos e a referência temporal do exemplo são lidos por inteiro")]
    public void Calculos_DoExemplo_NaoPerdemParte()
    {
        DeclaracoesDoDocumento lidas = Lidas();

        lidas.CalculosDosDados.Single().Regras.Select(static r => r.Contribui).Should().Equal("ATE_UM_SALARIO", "ACIMA_DE_UM_SALARIO");
        lidas.ReferenciaTemporal.Should().Be(new ReferenciaTemporalNoDocumento("FIM_INSCRICAO", null, null));
    }

    [Fact(DisplayName = "A divulgação e a taxa do exemplo são lidas por inteiro")]
    public void DivulgacaoETaxa_DoExemplo_NaoPerdemParte()
    {
        DeclaracoesDoDocumento lidas = Lidas();

        lidas.Divulgacao!.CamposPublicos.Should().Equal("NUMERO_INSCRICAO", "NOME_ABREVIADO");
        (lidas.Taxa!.Cobra, lidas.Taxa.Valor).Should().Be((true, "50.0"));
        lidas.Taxa.Fundamentos.Should().Equal("CADASTRO_UNICO", "DOACAO_MEDULA_OSSEA");
    }
}
