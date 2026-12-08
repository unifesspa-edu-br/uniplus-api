namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class ResumoDoGrupoNoModeloTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_TermoOuDocumentoCitaCampoDeMembro_Recusa(bool termo)
    {
        ConteudoDoModelo conteudo = ConteudoComCitacao("RENDA", termo);
        FieldError erro = Conferir(conteudo).Should().ContainSingle().Which;
        erro.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        erro.Error.Message.Should().Be(termo
            ? "A condição do termo 'LGPD' cita 'RENDA', que o formulário não coleta nem deriva, nem é conhecido antes dele."
            : "O documento exigido usa um dado que o modelo não coleta, não calcula e não recebe de outro formulário.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_TermoOuDocumentoCitaResumoDoGrupo_Aceita(bool termo) =>
        Conferir(ConteudoComCitacao("TOTAL", termo)).Should().BeEmpty();

    private static ConteudoDoModelo ConteudoComCitacao(string dado, bool termo)
    {
        PaginaDoModelo revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);
        ConteudoDoModelo conteudo = new("Modelo", [Pagina(), revisao], [], [], [], [Grupo("FAMILIA", 0, null, Item("RENDA") with { PaginaCodigo = null })]);
        return termo ? conteudo with { Termos = [Termo("LGPD", 0, Quando(dado))] }
            : conteudo with { ConjuntoDeDocumentos = Conjunto(Documento("RG", Quando(dado))) };
    }

    private static List<FieldError> Conferir(ConteudoDoModelo conteudo) =>
        ConferenciaDoConteudoDoModelo.Conferir(DeOutraFaseObrigatoria, conteudo,
            DadosCalculadosDoCatalogo.De([new DadoCalculadoDoCatalogo("TOTAL", "Total", "INSCRICAO", ["RENDA"])]), leitura: LeituraDoConteudoDoModelo.Inteira(conteudo), dadosRecusadosPeloCatalogo: new HashSet<string>(StringComparer.Ordinal));

    [Theory]
    [InlineData(true, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    [InlineData(false, null)]
    public void Conferir_PaginaQueCitaResumo_ExigeGrupoAnterior(bool mesmaPagina, string? codigo)
    {
        PaginaDoModelo primeira = Pagina("DADOS", 0, mesmaPagina ? Quando("TOTAL") : null);
        PaginaDoModelo segunda = Pagina("OUTRA", 1, mesmaPagina ? null : Quando("TOTAL"));
        PaginaDoModelo revisao = new("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);
        ConteudoDoModelo conteudo = new("Modelo", [primeira, segunda, revisao], [Item("OUTRO", 2) with { PaginaCodigo = "OUTRA" }], [], [], [Grupo("FAMILIA", 1, null, Item("RENDA") with { PaginaCodigo = null })]);
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([new DadoCalculadoDoCatalogo("TOTAL", "Total", "INSCRICAO", ["RENDA"])]);

        ConferenciaDoConteudoDoModelo.Conferir(DeOutraFaseObrigatoria, conteudo, catalogo, leitura: LeituraDoConteudoDoModelo.Inteira(conteudo), dadosRecusadosPeloCatalogo: new HashSet<string>(StringComparer.Ordinal))
            .Select(static e => e.Error.Code).Should().Equal(codigo is null ? [] : [codigo]);
    }
}
