namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DesignacoesDasBancasNaConferenciaDaRetificacaoTests
{
    [Fact]
    public async Task Conferir_BancaDaVersaoBaseComDesignacao_RecusaNoPonteiroDaLista()
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        BancaRequerida banca = BancasDeTeste.DaFase(TipoDeBanca.Entrevista);
        cenario.FaseDaBase.IncluirBancas([banca]);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [banca.Id] = new(true, true, 0, 0) });
        CondicoesConferidas resultado = await ConferirAsync(cenario);
        resultado.Alteracoes.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.BancaComDesignacaoNaoSai
            && erro.Field == "/cronograma/fases/0/bancasRequeridas" && erro.Error.Message.Contains(banca.Chave.Valor));
        await cenario.Servicos.ComposicaoDasBancas.Received(1).ResumirAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(banca.Id)), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    private static Task<CondicoesConferidas> ConferirAsync(CenarioDoCicloNovoNaConferencia cenario)
    {
        RetificacaoPeloDocumento origem = cenario.OrigemCom();
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]}]}}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = cenario.FaseDaBase.Chave.Valor;
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", cenario.FaseDaBase.Chave.Valor,
            "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas", TipoDaAlteracao.ParteRetirada)]);
        origem = origem with { Documento = origem.Documento with { Declaracoes = DeclaracoesDoDocumentoLidas.De(documento), Alteracoes = alteracoes } };
        origem = origem with { BancasRetiradas = BancaRetirada.Das(origem.Documento.Declaracoes, [cenario.FaseDaBase], [], alteracoes) };
        ConferenciaDasCondicoesDaRetificacao conferencia = new(cenario.Servicos.DadosDaExecucao(), cenario.Servicos.Comparacao);
        return conferencia.ConferirAsync(cenario.Processo, origem, new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
    }
}
