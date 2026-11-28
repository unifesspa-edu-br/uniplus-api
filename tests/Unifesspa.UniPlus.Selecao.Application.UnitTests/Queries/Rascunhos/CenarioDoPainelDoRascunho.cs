namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O que o painel e a conformidade legal do rascunho recebem: o cenário do rascunho, com o relógio fixo, os serviços do painel e a
/// montagem da configuração do documento. Cada teste troca só a porta que descreve.
/// </summary>
internal sealed class CenarioDoPainelDoRascunho
{
    public CenarioDoRascunho Rascunho { get; } = new();

    public ServicosDoCongelamentoDeTeste Servicos { get; } = new();

    public LeituraDoInstanteDoComando Instantes => new(Rascunho.Relogio, new ResolvedorFusoDeTeste());

    public ConfiguracaoDoRascunhoAPublicar Montagem => new(Rascunho.Leitura, Rascunho.UnidadesDoDocumento);

    public Task<Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>>> PainelAsync(Guid id) =>
        ObterConformidadeDoRascunhoQueryHandler.Handle(
            new ObterConformidadeDoRascunhoQuery(id), Rascunho.Rascunhos, Rascunho.Verificador, Instantes, Montagem, Servicos.Avaliacao(), CancellationToken.None);

    public Task<Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>> ConformidadeLegalAsync(
        Guid id, DateOnly? dataReferencia, CenarioDaConsultaDeConformidadeLegal consulta) =>
        ObterConformidadeLegalDoRascunhoQueryHandler.Handle(
            new ObterConformidadeLegalDoRascunhoQuery(id, dataReferencia),
            Rascunho.Rascunhos,
            Rascunho.Verificador,
            Instantes,
            Montagem,
            consulta.Consulta(),
            CancellationToken.None);
}
