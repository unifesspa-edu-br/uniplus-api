namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

/// <summary>
/// Quem assinava uma fase na versão publicada e quem assina no arquivo da retificação, para exibição na análise.
/// Não decide nada; é só leitura do cadastro atual.
/// </summary>
/// <param name="FaseChave">A chave da fase no documento.</param>
/// <param name="FaseNome">O nome do tipo da fase; nulo quando a fase incluída não pôde ser lida.</param>
/// <param name="Antes">Quem assinava na versão publicada, na ordem da lista.</param>
/// <param name="Agora">Quem assina no arquivo, na ordem da lista.</param>
public sealed record AssinantesDaFaseNaRetificacaoDto(
    string FaseChave, string? FaseNome, IReadOnlyList<AssinanteNaRetificacaoDto> Antes, IReadOnlyList<AssinanteNaRetificacaoDto> Agora)
{
    public override string ToString() => nameof(AssinantesDaFaseNaRetificacaoDto);
}

/// <summary>
/// Um assinante de uma fase na análise: a posição na lista, o nome e a unidade atuais do cadastro. O código da conta
/// não vem aqui.
/// </summary>
/// <param name="Posicao">A posição na lista, começando em 1.</param>
/// <param name="Nome">O nome atual do cadastro; nulo quando a pessoa não foi encontrada.</param>
/// <param name="Unidade">A unidade atual; nula quando a pessoa ou a unidade não foi encontrada.</param>
public sealed record AssinanteNaRetificacaoDto(int Posicao, string? Nome, UnidadeDoAssinanteDto? Unidade)
{
    public override string ToString() => nameof(AssinanteNaRetificacaoDto);
}
