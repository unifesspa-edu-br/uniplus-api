namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca do cadastro na configuração, pelo critério da operação; nula quando a operação não existe nela.</summary>
internal delegate BancaDaEtapa? BancaDoCadastro(ConfiguracaoPublicada configuracao, Guid bancaId);
