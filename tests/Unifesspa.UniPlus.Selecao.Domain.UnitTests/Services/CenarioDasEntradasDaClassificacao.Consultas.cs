namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

/// <summary>As consultas do cálculo e da importação das notas sobre o mesmo processo.</summary>
internal sealed partial class CenarioDasEntradasDaClassificacao
{
    internal ILeitorDasEdicoesDoEnem EdicoesDoEnem { get; } = Substitute.For<ILeitorDasEdicoesDoEnem>();

    /// <summary>Pergunta a situação do cálculo do item na versão vigente, como a consulta.</summary>
    internal async Task<SituacaoDecidida> SituarAsync(Guid produtoId, DateTimeOffset instante)
    {
        IProcessoSeletivoRepository processos = Processos();
        return (await Situacoes(processos).SituarAsync(
            new(_processoId, produtoId, await VigenteAsync(processos), instante), null, CancellationToken.None)).Value!;
    }

    /// <summary>Consulta a situação da importação com o acesso decidido na versão dada.</summary>
    internal Task<Result<SituacaoDaImportacaoDasNotasDto>> ConsultarImportacaoAsync(
        Guid versaoAutorizada, DateTimeOffset instante, IVerificadorDeAcesso verificador)
    {
        IProcessoSeletivoRepository processos = Processos();
        ConfiguracaoVigenteDoProcesso configuracoes = new(processos, _codecs);
        LeituraDoResumoDaImportacaoDasNotas resumos = new(EdicoesDoEnem, Conflitos, Participantes);
        LeituraDaSituacaoDaImportacaoDasNotas importacao = new(
            Conferencia(processos, Notas()), ConfirmacaoDaImportacao(), resumos, Situacoes(processos));
        return new ConsultaDaSituacaoDaImportacaoDasNotas(configuracoes, importacao, verificador, new LeituraDireta(), new RelogioFixo(instante))
            .ObterAsync(new(_processoId, EtapaDoEnem.Id, Ato(versaoAutorizada)), CancellationToken.None);
    }

    internal Task<Result<AndamentoDoCalculoDaClassificacaoDto>> ConsultarAndamentoAsync(
        Guid versaoAutorizada, DateTimeOffset instante, Guid etapaProcessoId)
    {
        IProcessoSeletivoRepository processos = Processos();
        Atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_atos);
        LeituraDaOcorrenciaDoItem ocorrencias = new(new(Atos, new(processos, _codecs)));
        ConsultaDoAndamentoDoCalculo consulta = new(new(processos, _codecs), ocorrencias, Ultimos,
            new(ConfirmacaoDaImportacao(), ocorrencias), new LeituraDireta(), new RelogioFixo(instante));
        return consulta.ObterAsync(new(_processoId, etapaProcessoId, Ato(versaoAutorizada)), CancellationToken.None);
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

    private sealed class LeituraDireta : ILeituraNoMesmoInstante
    {
        public Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken) => leitura(cancellationToken);
    }
}
