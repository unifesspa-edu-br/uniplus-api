namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormulariosNaRetificacaoPelaPortaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Comparar_FormularioIneditoComOpcaoExplicita_ConfereFase(bool concluida)
    {
        JsonObject anterior = JsonNode.Parse("""{"formularios":[]}""")!.AsObject();
        JsonObject enviado = JsonNode.Parse("""{"formularios":[{"codigo":"NOVO","faseChave":"inscricao","obrigatorio":false,"permiteEnviarComOCadastroEmAnalise":false}]}""")!.AsObject();
        AlteracoesDoDocumento alteracoes = DiferencasDoDocumento.Entre(anterior, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        alteracoes.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            "/formularios", "NOVO", null, "/formularios/0", TipoDaAlteracao.ParteIncluida));
        IReadOnlyList<FieldError> causas = ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(0, "NOVO", "inscricao")], [], Andamento(concluida, false));
        if (concluida)
        {
            FieldError causa = causas.Should().ContainSingle().Which;
            causa.Field.Should().Be("/formularios/0");
            causa.Error.Code.Should().Be(RetificacaoErrorCodes.FaseConcluidaAlterada);
        }
        else causas.Should().BeEmpty();
    }
    [Fact]
    public void Comparar_ReinclusaoComDestinoConcluido_RecusaCampoEProtegeDestino()
    {
        ParesDaReinclusao(false, true).Should().BeEquivalentTo(new (string?, string)[] {
            ("/formularios/0/faseChave", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
            ("/formularios/0", RetificacaoErrorCodes.FaseConcluidaAlterada),
            ("/formularios/0/faseChave", RetificacaoErrorCodes.FaseConcluidaAlterada) });
    }

    [Fact]
    public void Comparar_ReinclusaoComOrigemHistoricaConcluida_RecusaSomenteAlcance()
    {
        ParesDaReinclusao(true, false).Should().Equal(
            ("/formularios/0/faseChave", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    private static (string?, string)[] ParesDaReinclusao(bool origemConcluida, bool destinoConcluido)
    {
        JsonObject anterior = JsonNode.Parse("""{"formularios":[]}""")!.AsObject();
        JsonObject enviado = JsonNode.Parse("""{"formularios":[{"codigo":"NOVO","faseChave":"outra"}]}""")!.AsObject();
        AlteracoesDoDocumento alteracoes = DiferencasDoDocumento.Entre(anterior, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesPublicadas());
        IReadOnlyList<FieldError> alcance = AlteracoesAceitasNaRetificacao.Conferir(alteracoes);
        IReadOnlyList<FieldError> fase = ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(0, "NOVO", "outra")], [], Andamento(origemConcluida, destinoConcluido));
        return [.. alcance.Concat(fase).Select(static causa => (causa.Field, causa.Error.Code))];
    }

    private static PartesJaPublicadas PartesPublicadas() => new(new Dictionary<string, IReadOnlyDictionary<string, JsonNode?>>
    {
        ["/formularios"] = new Dictionary<string, JsonNode?> { ["NOVO"] = JsonNode.Parse("""{"codigo":"NOVO","faseChave":"inscricao"}""") },
    });

    private static AndamentoDasFases Andamento(bool origemConcluida, bool destinoConcluido)
    {
        DateTimeOffset instante = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);
        FaseCronograma[] fases = [Fase("inscricao", 1, origemConcluida), Fase("outra", 2, destinoConcluido)];
        DadosDaExecucao dados = new() { Instante = instante, FasesIniciadas = new([new(fases[0].TipoFaseOrigemId, fases[0].UnidadeResponsavel?.OrigemId), new(fases[1].TipoFaseOrigemId, fases[1].UnidadeResponsavel?.OrigemId)]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        return new AndamentoDasFases(fases, [], dados);
    }

    private static FaseCronograma Fase(string chave, int ordem, bool concluida)
    {
        DateTimeOffset instante = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);
        return FaseCronograma.Criar(ChaveLocal.Criar(chave).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(ordem == 1 ? Guid.Parse("11111111-1111-7111-8111-111111111111") : Guid.Parse("22222222-2222-7222-8222-222222222222"), chave.ToUpperInvariant(), OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: instante.AddDays(-5), Fim: instante.AddDays(concluida ? -1 : 1), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
    }
}
