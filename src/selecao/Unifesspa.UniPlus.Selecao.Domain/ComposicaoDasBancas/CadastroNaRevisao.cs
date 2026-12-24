namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cadastro de uma banca e a revisão em que ele estava quando foi lido.</summary>
public sealed record CadastroNaRevisao(CadastroDaBanca Cadastro, RevisaoDoRegistro Revisao);
