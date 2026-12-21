namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using System.Collections.Generic;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;

/// <summary>
/// Lê o vocabulário fechado de tipos de fase (UNI-REQ-0139). Não há estado a consultar: o
/// conjunto é governado por código e muda por versão da API, não por cadastro — embora as
/// quatorze fases estruturais nasçam semeadas (<c>TipoFaseSeed</c>). O vocabulário tem quinze:
/// a importação das notas do ENEM é cadastrada pelo endpoint administrativo, sem semente
/// (ADR-0062, Emenda 2), primeiro em HML e depois em PRD apenas por ordem do LT.
/// </summary>
public sealed record ListarCodigosTipoFaseQuery : IQuery<IReadOnlyList<TipoFaseVocabularioDto>>;
