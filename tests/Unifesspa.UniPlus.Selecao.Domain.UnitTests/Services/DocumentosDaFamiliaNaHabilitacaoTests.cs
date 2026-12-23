namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaFamiliaNaHabilitacao;

/// <summary>A família informada na habilitação decide que documentos se pedem, e a quem (UNI-REQ-0147).</summary>
public sealed class DocumentosDaFamiliaNaHabilitacaoTests
{
    private static readonly string PaginaDaInscricao = DefinicaoDoProcesso.CodigoDaPagina(
        FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), ApoioDaAvaliacaoDosDocumentos.Secao);

    private static readonly (string, string?)[] DaCandidata = [("rg", null), ("cpf", null)];

    [Fact(DisplayName = "Quem mora só entrega o próprio RG e o próprio CPF, e nada em nome de outra pessoa")]
    public void MoraSo_SoOsDocumentosDaCandidata()
    {
        Cenario cenario = Montar();

        ResultadoDaAvaliacaoDaInscricao resultado = Avaliar(cenario.Configuracao, "LB_EP", Candidata);

        Faltas(cenario, resultado).Should().BeEquivalentTo(DaCandidata);
    }

    [Fact(DisplayName = "Com filho menor, a mãe entrega identidade e CPF, e o filho só recebe o pedido próprio dos menores")]
    public void FilhoMenor_PedidoProprioDosMenores()
    {
        Cenario cenario = Montar();

        ResultadoDaAvaliacaoDaInscricao resultado = Avaliar(cenario.Configuracao, "LB_EP", Candidata, Mae, Filho);

        Faltas(cenario, resultado).Should().BeEquivalentTo(
        [
            .. DaCandidata,
            ("cin do membro | rg do membro", "mae"),
            ("cpf do membro", "mae"),
            ("certidão do menor | cin do menor | cpf do menor | rg do menor", "filho"),
        ]);
    }

    [Fact(DisplayName = "Com irmão menor, a mãe e o irmão entregam identidade e CPF, e nenhum documento dos menores")]
    public void IrmaoMenor_DocumentosDeMembro()
    {
        Cenario cenario = Montar();

        ResultadoDaAvaliacaoDaInscricao resultado = Avaliar(cenario.Configuracao, "LB_EP", Candidata, Mae, Irmao);

        Faltas(cenario, resultado).Should().BeEquivalentTo(
        [
            .. DaCandidata,
            ("cin do membro | rg do membro", "mae"),
            ("cpf do membro", "mae"),
            ("cin do membro | rg do membro", "irmao"),
            ("cpf do membro", "irmao"),
        ]);
    }

    [Fact(DisplayName = "Na vaga sem critério de renda, a família não é perguntada e nenhum documento dela é pedido")]
    public void VagaSemRenda_SemFamilia()
    {
        Cenario cenario = Montar();

        ResultadoDaAvaliacaoDaInscricao resultado = Avaliar(cenario.Configuracao, "LI_EP", Candidata, Mae, Filho);

        resultado.Formulario.Grupos.Should().ContainSingle().Which.Visivel.Should().Be(Ternario.Falso);
        Faltas(cenario, resultado).Should().BeEquivalentTo(DaCandidata);
    }

    [Fact(DisplayName = "Avaliar os formulários da inscrição não traz página, dependência nem documento da habilitação")]
    public void FormulariosDaInscricao_NadaDaHabilitacao()
    {
        Cenario cenario = Montar();
        ConfiguracaoAvaliavel daInscricao = cenario.Configuracao with { FormulariosAvaliados = cenario.Configuracao.FormulariosQueServemAInscricao };

        ResultadoDaAvaliacaoDaInscricao resultado = Avaliar(daInscricao, "LB_EP", Candidata, Mae, Filho);

        AvaliacaoFormulario filtrada = AvaliacaoDaInscricao.DosFormulariosAvaliados(daInscricao, resultado.Formulario);
        filtrada.Paginas.Select(static p => p.Codigo).Should().Equal(PaginaDaInscricao);
        filtrada.Grupos.Should().BeEmpty();
        AvaliacaoDaInscricao.Dependencias(daInscricao).Grupos.Should().BeEmpty();
        resultado.Documentos.DosFormulariosAvaliados.Should().BeEmpty();
        resultado.Documentos.Ausentes.Should().BeEmpty();
    }
}
