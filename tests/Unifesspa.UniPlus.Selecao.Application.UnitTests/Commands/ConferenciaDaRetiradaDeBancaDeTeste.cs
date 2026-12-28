namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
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

    /// <param name="cenario">O cenário com a banca que o documento retira.</param>
    /// <param name="daUnidade">As bancas que a unidade cadastrou no processo.</param>
    internal static Task<CondicoesConferidas> ConferirAsync(CenarioDoCicloNovoNaConferencia cenario, params IdentidadeDaBanca[] daUnidade)
    {
        ConferenciaDasCondicoesDaRetificacao conferencia = new(
            cenario.Servicos.DadosDaExecucao(), cenario.Servicos.Comparacao, cenario.Servicos.Portarias());
        return conferencia.ConferirAsync(cenario.Processo, SemAsBancasDaFase(cenario, daUnidade),
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
    }

    private static RetificacaoPeloDocumento SemAsBancasDaFase(CenarioDoCicloNovoNaConferencia cenario, IdentidadeDaBanca[] daUnidade)
    {
        RetificacaoPeloDocumento origem = cenario.OrigemCom();
        DeclaracoesDoDocumento declaracoes = DeclaracoesSemBancasNa(cenario.FaseDaBase);
        AlteracoesDoDocumento alteracoes = RetiradaDasBancasDa(cenario.FaseDaBase);
        IReadOnlyList<BancaRetirada> retiradas = BancaRetirada.Das(declaracoes, [cenario.FaseDaBase], [], alteracoes);
        return origem with
        {
            Documento = origem.Documento with
            {
                Declaracoes = declaracoes,
                Alteracoes = alteracoes,
                BancasRetiradas = retiradas,
                CadastradasQueSaemComAOrigem = BancaRetirada.DasCadastradasAoLado(retiradas, daUnidade),
            },
        };
    }

    private static AlteracoesDoDocumento RetiradaDasBancasDa(FaseCronograma fase) => new([new("/cronograma/fases", fase.Chave.Valor,
        "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas", TipoDaAlteracao.ParteRetirada)]);

    private static DeclaracoesDoDocumento DeclaracoesSemBancasNa(FaseCronograma fase)
    {
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]}]}}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = fase.Chave.Valor;
        return DeclaracoesDoDocumentoLidas.De(documento);
    }
}
