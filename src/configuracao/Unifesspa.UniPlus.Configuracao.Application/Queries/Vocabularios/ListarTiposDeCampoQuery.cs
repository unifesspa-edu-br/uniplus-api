namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Consulta os códigos e rótulos dos tipos de campo do formulário.</summary>
public sealed record ListarTiposDeCampoQuery : IQuery<IReadOnlyList<CodigoComRotulo<TipoDeCampo>>>;
