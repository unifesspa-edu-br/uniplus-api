namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

/// <summary>
/// A posição de cada parte do formulário na coleta é a que ela tem no documento exportado: formulários, campos, grupos, páginas e
/// termos saem na mesma ordem que o serializador escreve, e as recusas apontam essa posição.
/// </summary>
public sealed class ColetaDoFormularioNaOrdemDoDocumentoTests
{
    [Fact(DisplayName = "Os formulários saem na ordem ordinal do código, e cada coleta traz os campos e os termos na ordem declarada")]
    public void DosFormularios_SaemNaOrdemDoDocumento()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [Item("DIPLOMA", 3), Item("CERTIFICADO", 1)]).IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita("TEM_RENDA", 1), TermoQueCita("TEM_RENDA", 0)])
            .IsSuccess.Should().BeTrue();

        IReadOnlyList<ColetaDoFormulario> coletas = ColetaDoFormulario.DosFormularios(processo.Declaracao());

        coletas.Select(static coleta => coleta.Formulario.Codigo.Valor).Should().Equal(
            OrdemDaConfiguracao.Formularios(processo.Formularios).Select(static formulario => formulario.Codigo.Valor));
        ColetaDoFormulario habilitacao = coletas.Single(static coleta => coleta.Formulario.Codigo.Valor == "HABILITACAO");
        habilitacao.Itens.Select(static item => item.DadoCodigo).Should().Equal("CERTIFICADO", "DIPLOMA");
        habilitacao.Termos.Select(static termo => termo.Codigo).Should().Equal("TERMO_0", "TERMO_1");
        habilitacao.CamposComCaminho.Select(static campo => campo.Caminho).Should().Equal("itens[0].dadoCodigo", "itens[1].dadoCodigo");
    }

    [Fact(DisplayName = "A ordenação da configuração põe as páginas na ordem crescente de ordem")]
    public void Paginas_SaemPelaOrdemDaConfiguracao()
    {
        IReadOnlyList<PaginaDoFormulario> paginas = [.. PaginasComExibicao(null).Reverse()];

        OrdemDaConfiguracao.Paginas(paginas).Select(static pagina => pagina.Ordem).Should().BeInAscendingOrder().And.HaveCount(paginas.Count);
    }

    [Fact(DisplayName = "A ordenação da configuração põe os termos exigidos na ordem crescente de ordem")]
    public void Termos_SaemPelaOrdemDaConfiguracao()
    {
        TermoExigidoFormulario[] termos = [TermoQueCita("A", 2), TermoQueCita("A", 0), TermoQueCita("A", 1)];

        OrdemDaConfiguracao.TermosDoFormulario(termos).Select(static termo => termo.Ordem).Should().Equal(0, 1, 2);
    }
}
