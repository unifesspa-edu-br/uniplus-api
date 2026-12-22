namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class AlteracoesAceitasNaRetificacaoTests
{
    private const string Fases = "/cronograma/fases";
    private const string Etapas = "/etapas";

    private static AlteracoesDoDocumento.Alteracao Alt(string bloco, string? chave, string? campo, string ponteiro) => new(bloco, chave, campo, ponteiro, campo is null ? TipoDaAlteracao.ParteIncluida : TipoDaAlteracao.CampoAlterado);

    private static IReadOnlyList<FieldError> Conferir(params AlteracoesDoDocumento.Alteracao[] alteracoes) =>
        AlteracoesAceitasNaRetificacao.Conferir(new AlteracoesDoDocumento(alteracoes));

    [Fact]
    public void Conferir_FaseDaEtapaAlterada_AceitaSomenteAFase() =>
        Conferir(Alt(Etapas, "etapa", "faseChave", "/etapas/0/faseChave"), Alt(Etapas, "etapa", "peso", "/etapas/0/peso"))
            .Select(e => (e.Field, e.Error.Code)).Should().Equal(("/etapas/0/peso", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));

    [Theory(DisplayName = "O início e o fim de fase e de etapa existentes são aceitos")]
    [InlineData(Fases, "inicio")]
    [InlineData(Fases, "fim")]
    [InlineData(Etapas, "inicio")]
    [InlineData(Etapas, "fim")]
    public void Conferir_InicioOuFimDeParteExistente_Aceita(string bloco, string campo) =>
        Conferir(Alt(bloco, "ficha", campo, $"{bloco}/0/{campo}")).Should().BeEmpty();

    [Fact(DisplayName = "Nenhuma diferença não recusa nada")]
    public void Conferir_SemDiferencas_NaoRecusa() =>
        AlteracoesAceitasNaRetificacao.Conferir(AlteracoesDoDocumento.Nenhuma).Should().BeEmpty();

    [Theory(DisplayName = "Qualquer outro campo da fase ou da etapa é recusado no ponteiro da diferença")]
    [InlineData(Fases, "unidadeResponsavelCodigo")]
    [InlineData(Etapas, "peso")]
    public void Conferir_OutroCampoDaParte_Recusa(string bloco, string campo)
    {
        IReadOnlyList<FieldError> causas = Conferir(Alt(bloco, "ficha", campo, $"{bloco}/0/{campo}"));

        causas.Should().ContainSingle();
        causas[0].Field.Should().Be($"{bloco}/0/{campo}");
        causas[0].Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Fact(DisplayName = "Retirar parte existente é recusado com a mensagem de parte")]
    public void Conferir_ParteRetirada_RecusaDizendoQueNaoSeIncluiNemRetira()
    {
        IReadOnlyList<FieldError> causas = Conferir(new AlteracoesDoDocumento.Alteracao("/classificacao", "ficha", null, "/classificacao", TipoDaAlteracao.ParteRetirada));

        causas.Should().ContainSingle();
        causas[0].Error.Message.Should().Contain("retirada de fase e de etapa que ainda não começaram");
    }

    [Theory]
    [InlineData(TipoDaAlteracao.ParteRetirada, null, "/formularios")]
    [InlineData(TipoDaAlteracao.CampoAlterado, "obrigatorio", "/formularios/0/obrigatorio")]
    public void Conferir_FormularioRetiradoOuObrigatoriedadeAlterada_Recusa(TipoDaAlteracao tipo, string? campo, string ponteiro)
    {
        IReadOnlyList<FieldError> causas = Conferir(new AlteracoesDoDocumento.Alteracao("/formularios", "INSCRICAO", campo, ponteiro, tipo));
        causas.Should().ContainSingle().Which.Field.Should().Be(ponteiro);
        causas[0].Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Fact(DisplayName = "Início de parte que está fora das fases e das etapas não é prazo e é recusado")]
    public void Conferir_InicioForaDeFaseOuEtapa_Recusa() =>
        Conferir(Alt("/classificacao", null, "inicio", "/classificacao/inicio")).Should().ContainSingle();

    [Fact(DisplayName = "Cada ponteiro recebe uma recusa só, e o prazo aceito não esconde a recusa de outro local")]
    public void Conferir_VariasDiferencas_UmaRecusaPorPonteiro()
    {
        IReadOnlyList<FieldError> causas = Conferir(
            Alt(Fases, "ficha", "fim", $"{Fases}/0/fim"),
            Alt("/etapas", "prova", "peso", "/etapas/1/peso"),
            Alt("/etapas", "prova", "peso", "/etapas/1/peso"),
            Alt("/distribuicaoVagas", null, null, "/distribuicaoVagas/3"));

        causas.Select(causa => causa.Field).Should().Equal("/etapas/1/peso", "/distribuicaoVagas/3");
    }
    [Fact]
    public void Conferir_OpcaoDeEnvioAlterada_Aceita() =>
        Conferir(new AlteracoesDoDocumento.Alteracao("/formularios", null, "formularios/0/permiteEnviarComOCadastroEmAnalise",
            "/formularios/0/permiteEnviarComOCadastroEmAnalise", TipoDaAlteracao.CampoAlterado)).Should().BeEmpty();

    [Theory]
    [InlineData("/formularios/0/titulo", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/formularios/0", TipoDaAlteracao.ParteIncluida)]
    [InlineData("/formularios", TipoDaAlteracao.ParteRetirada)]
    public void Conferir_OutraAlteracaoDoFormulario_Recusa(string ponteiro, TipoDaAlteracao tipo) =>
        Conferir(new AlteracoesDoDocumento.Alteracao("/formularios", null, null, ponteiro, tipo)).Should().ContainSingle()
            .Which.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);

    [Theory]
    [InlineData(Fases, "bancasRequeridas", "integrantes")]
    [InlineData(Fases, "bancasRequeridas", "modo")]
    [InlineData(Etapas, "bancas", "suplentes")]
    [InlineData(Etapas, "bancas", "quorum")]
    public void Conferir_RegraDeBancaMantida_Aceita(string bloco, string lista, string campo) =>
        Conferir(Alt(bloco, "lugar", $"{lista}/banca/regraDeDeliberacao/{campo}", $"{bloco}/0/{lista}/0/regraDeDeliberacao/{campo}")).Should().BeEmpty();

    [Fact]
    public void Conferir_ModalidadesDaBancaMantida_Aceita() =>
        Conferir(Alt(Fases, "fase", "bancasRequeridas/banca/modalidadesDaConvocacao/0", "/modalidadesDaConvocacao/0"))
            .Should().BeEmpty();

    [Fact]
    public void ListaDasAlteracoesAceitas_IncluiModalidadesDaConvocacao() =>
        AlteracoesAceitasNaRetificacao.ListaDasAlteracoesAceitas.Should().Contain("modalidades da convocação atendidas");

    [Theory]
    [InlineData("tipoBancaCodigo")]
    [InlineData("categoriasDocumentoCodigos/0")]
    [InlineData("formaDeAtribuicaoAosAvaliadores")]
    [InlineData("criterioDeAtribuicaoDoRecurso")]
    [InlineData("formaDaSessao/tipo")]
    [InlineData("declaracaoDeParticipacao/texto")]
    public void Conferir_OutroCampoDaBancaMantida_Recusa(string campo)
    {
        string ponteiro = $"{Fases}/0/bancasRequeridas/0/{campo}";
        Conferir(Alt(Fases, "fase", $"bancasRequeridas/banca/{campo}", ponteiro))
            .Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }
    [Theory]
    [InlineData(Fases, "bancasRequeridas", TipoDaAlteracao.CampoAlterado)]
    [InlineData(Fases, "bancasRequeridas", TipoDaAlteracao.ParteIncluida)]
    [InlineData(Fases, "bancasRequeridas", TipoDaAlteracao.ParteRetirada)]
    [InlineData(Fases, "bancasRequeridas", TipoDaAlteracao.OrdemAlterada)]
    [InlineData(Etapas, "bancas", TipoDaAlteracao.CampoAlterado)]
    [InlineData(Etapas, "bancas", TipoDaAlteracao.ParteIncluida)]
    [InlineData(Etapas, "bancas", TipoDaAlteracao.ParteRetirada)]
    [InlineData(Etapas, "bancas", TipoDaAlteracao.OrdemAlterada)]
    public void Conferir_ItensDeBancaMantida_Aceita(string bloco, string lista, TipoDaAlteracao tipo) =>
        Conferir(new AlteracoesDoDocumento.Alteracao(bloco, "lugar", $"{lista}/banca/itensDeConferencia", $"{bloco}/0/{lista}/0/itensDeConferencia/0", tipo)).Should().BeEmpty();

    [Theory]
    [InlineData(null)]
    [InlineData("peso")]
    public void Conferir_AlteracaoNaoAceita_MensagemDescreveItensEInclusao(string? campo)
    {
        FieldError recusa = Conferir(new AlteracoesDoDocumento.Alteracao(Etapas, "etapa", campo, "/etapas/0/peso", TipoDaAlteracao.CampoAlterado)).Should().ContainSingle().Which;
        recusa.Error.Message.Should().Contain("composição, modo de decisão, itens de conferência e declaração de impedimento de quem avaliou de bancas mantidas em fase não iniciada");
        recusa.Error.Message.Should().Contain("inclusão de nova fase e de nova etapa");
        recusa.Error.Message.Should().Contain("banca responsável de item de publicação prevista em fase não iniciada e sem publicação do item");
    }

    [Theory]
    [InlineData(Fases)]
    [InlineData(Etapas)]
    public void Conferir_BancaResponsavelDoProduto_Aceita(string bloco) =>
        Conferir(Alt(bloco, "lugar", "publicacoesPrevistas/0/bancaResponsavelChave", $"{bloco}/0/publicacoesPrevistas/0/bancaResponsavelChave")).Should().BeEmpty();
    [Theory]
    [InlineData("itensDeAvaliacao", TipoDaAlteracao.ParteIncluida)]
    [InlineData("itensDeAvaliacao", TipoDaAlteracao.ParteRetirada)]
    [InlineData("itensDeAvaliacao", TipoDaAlteracao.OrdemAlterada)]
    [InlineData("escalaDeAtendimento", TipoDaAlteracao.ParteIncluida)]
    [InlineData("escalaDeAtendimento", TipoDaAlteracao.ParteRetirada)]
    [InlineData("escalaDeAtendimento", TipoDaAlteracao.OrdemAlterada)]
    public void Conferir_ListaDeEtapaExistenteAlterada_RecusaNoItem(string lista, TipoDaAlteracao tipo)
    {
        string ponteiro = $"/etapas/0/{lista}/0";
        FieldError recusa = Conferir(new AlteracoesDoDocumento.Alteracao(Etapas, "etapa", lista, ponteiro, tipo)).Should().ContainSingle().Which;
        recusa.Field.Should().Be(ponteiro);
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Theory]
    [InlineData(Fases)]
    [InlineData(Etapas)]
    public void Conferir_ParteNovaAoFim_Aceita(string bloco) =>
        Conferir(new AlteracoesDoDocumento.Alteracao(bloco, "nova", null, $"{bloco}/1", TipoDaAlteracao.ParteIncluida)).Should().BeEmpty();

    [Theory]
    [InlineData(Fases, "bancasRequeridas")]
    [InlineData(Etapas, "bancas")]
    public void Conferir_BancaNova_Aceita(string bloco, string lista) =>
        Conferir(new AlteracoesDoDocumento.Alteracao(bloco, "parte", lista, $"{bloco}/0/{lista}/0", TipoDaAlteracao.ParteIncluida)).Should().BeEmpty();
    [Theory]
    [InlineData("assinantes")]
    [InlineData("assinantes/0")]
    public void Conferir_AssinantesDaFaseAlterados_Aceita(string campo) =>
        Conferir(Alt(Fases, "fase", campo, $"{Fases}/0/{campo}")).Should().BeEmpty();
}
