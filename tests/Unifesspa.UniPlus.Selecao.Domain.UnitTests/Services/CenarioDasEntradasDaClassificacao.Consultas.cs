namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As consultas do cálculo sobre o mesmo processo.</summary>
internal sealed partial class CenarioDasEntradasDaClassificacao
{
    /// <summary>Pergunta a situação do cálculo do item na versão vigente, como a consulta.</summary>
    internal async Task<SituacaoDecidida> SituarAsync(Guid produtoId, DateTimeOffset instante)
    {
        IProcessoSeletivoRepository processos = Processos();
        return (await Situacoes(processos).SituarAsync(
            new(_processoId, produtoId, await VigenteAsync(processos), instante), null, CancellationToken.None)).Value!;
    }

    private SituacaoDoCalculoDoItem Situacoes(IProcessoSeletivoRepository processos)
    {
        Atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_atos);
        ConferenciaDoCalculoDaClassificacao conferencia = Conferencia(processos, Notas());
        LeituraDaOcorrenciaDoItem ocorrencias = new(new(Atos, new(processos, _codecs)));
        return new(ocorrencias, Ultimos, new(ConfirmacaoDaImportacao(), ocorrencias), new(conferencia), conferencia);
    }

    private LeituraDaConfirmacaoDaImportacaoDasNotas ConfirmacaoDaImportacao()
    {
        ILeitorDosDadosAtuaisDaImportacaoDasNotas dados = Substitute.For<ILeitorDosDadosAtuaisDaImportacaoDasNotas>();
        dados.LerAsync(default, default, default, default).ReturnsForAnyArgs(_ => DadosDaImportacao);
        return new(Confirmacoes, dados);
    }
}
