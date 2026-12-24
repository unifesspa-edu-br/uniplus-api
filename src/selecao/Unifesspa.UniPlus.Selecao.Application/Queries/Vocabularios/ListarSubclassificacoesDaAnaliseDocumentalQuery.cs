namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using System.Collections.Generic;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Consulta as subclassificações do motivo da análise documental com código e rótulo.</summary>
public sealed record ListarSubclassificacoesDaAnaliseDocumentalQuery
    : IQuery<IReadOnlyList<CodigoComRotulo<SubclassificacaoDaAnaliseDocumental>>>;
