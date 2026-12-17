namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ConferenciaDaRetiradaDeBancaDeTeste
{
    internal static CenarioDoCicloNovoNaConferencia Preparar(bool confirmada, out BancaRequerida banca)
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        banca = BancasDeTeste.DaFase(TipoDeBanca.Entrevista);
        cenario.FaseDaBase.IncluirBancas([banca]);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [banca.Id] = new(true, confirmada, 0, 0) });
        return cenario;
    }

    internal static Task<CondicoesConferidas> ConferirAsync(CenarioDoCicloNovoNaConferencia cenario)
    {
        RetificacaoPeloDocumento origem = cenario.OrigemCom();
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]}]}}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = cenario.FaseDaBase.Chave.Valor;
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", cenario.FaseDaBase.Chave.Valor,
            "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas", TipoDaAlteracao.ParteRetirada)]);
        origem = origem with { Documento = origem.Documento with { Declaracoes = DeclaracoesDoDocumentoLidas.De(documento), Alteracoes = alteracoes } };
        origem = origem with { Documento = origem.Documento with { BancasRetiradas = BancaRetirada.Das(origem.Documento.Declaracoes, [cenario.FaseDaBase], [], alteracoes) } };
        ConferenciaDasCondicoesDaRetificacao conferencia = new(cenario.Servicos.DadosDaExecucao(), cenario.Servicos.Comparacao);
        return conferencia.ConferirAsync(cenario.Processo, origem, new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
    }
}
