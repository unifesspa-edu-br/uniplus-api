namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDoDocumentoDeRetificacaoQueRetiraBanca
{
    internal CenarioDoCicloNovoNaConferencia Ciclo { get; } = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
    internal BancaRequerida Banca { get; } = BancasDeTeste.DaFase(TipoDeBanca.Entrevista);
    internal FaseCronograma Fase => Ciclo.Processo.CronogramaFases.Single();

    internal CenarioDoDocumentoDeRetificacaoQueRetiraBanca() => Fase.IncluirBancas([Banca]);

    internal DocumentoDaRetificacao PrepararDocumento(bool presente = false)
    {
        JsonArray bancas = new(Fase.BancasRequeridas.Where(item => presente || item.Id != Banca.Id)
            .Select(item => (JsonNode)new JsonObject { ["chave"] = item.Chave.Valor }).ToArray());
        JsonObject enviado = new() { ["cronograma"] = new JsonObject { ["fases"] = new JsonArray(new JsonObject { ["chave"] = Fase.Chave.Valor, ["bancasRequeridas"] = bancas }) } };
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", Fase.Chave.Valor, "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas", TipoDaAlteracao.ParteRetirada)]);
        return DocumentoDaRetificacao.DoProcesso(alteracoes, new([], []), Ciclo.Processo, DeclaracoesDoDocumentoLidas.De(enviado), enviado);
    }
}
