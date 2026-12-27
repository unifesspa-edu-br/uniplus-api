namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FaseDaRetificacaoDeTeste;

public sealed class DeclaracoesDoRecursoEmFaseIniciadaTests
{
    private static readonly (string Campo, string Primeiro, string Segundo)[] Campos =
    [
        ("criterioDeAtribuicaoDoRecurso", "\"QUEM_AVALIOU\"", "\"SEM_PREFERENCIA\""),
        ("bancaQueJulgaORecurso", "\"PROPRIA_BANCA\"", "\"OUTRA_BANCA_DA_ANALISE\""),
        ("presidenciaPodeRedesignarAnalise", "true", "false"),
        ("presidenciaPodeRedesignarRecurso", "true", "false"),
    ];

    [Fact]
    public void Conferir_CadaDeclaracaoIncluidaTrocadaOuRetirada_RecusaEmFaseIniciadaOuConcluida()
    {
        foreach ((string campo, string primeiro, string segundo) in Campos)
        {
            ConferirMudanca(campo, null, primeiro, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
            ConferirMudanca(campo, primeiro, segundo, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
            ConferirMudanca(campo, primeiro, null, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
            ConferirMudanca(campo, null, primeiro, -1, RetificacaoErrorCodes.FaseConcluidaAlterada);
            ConferirMudanca(campo, primeiro, segundo, -1, RetificacaoErrorCodes.FaseConcluidaAlterada);
            ConferirMudanca(campo, primeiro, null, -1, RetificacaoErrorCodes.FaseConcluidaAlterada);
        }
    }

    private static void ConferirMudanca(string campo, string? antes, string? depois, int fim, string codigo)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-10), Instante.AddDays(fim)));
        fase.IncluirBancas([BancaRequerida.Criar(ChaveDe("banca"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [], BancasDeTeste.Regra())]);
        JsonObject anterior = Documento(campo, antes), enviado = Documento(campo, depois);
        AlteracoesDoDocumento alteracoes = DiferencasDoDocumento.Entre(anterior, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        alteracoes.Itens.Should().ContainSingle();
        ConferenciaDasBancasEmFaseIniciada.Conferir(alteracoes, new([fase], [], Dados(Iniciadas(fase))))
            .Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
    }

    private static JsonObject Documento(string campo, string? valor)
    {
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"chave":"prova","bancasRequeridas":[{"chave":"banca"}]}]}}""")!.AsObject();
        if (valor is not null) documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]![campo] = JsonNode.Parse(valor);
        return documento;
    }
}
