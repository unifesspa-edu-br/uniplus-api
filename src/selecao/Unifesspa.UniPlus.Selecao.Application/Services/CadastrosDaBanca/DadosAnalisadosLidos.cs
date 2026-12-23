namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

/// <summary>O valor dos dados que a etapa analisa num cadastro, com o que decide como aparecem a quem consulta.</summary>
/// <param name="Respostas">O que a pessoa candidata declarou.</param>
/// <param name="Calculados">Os dados que a etapa analisa com o valor usado na avaliação, por pessoa.</param>
/// <param name="Rotulos">Como a banca identifica cada pessoa dos grupos, pelo grupo e pela ocorrência.</param>
/// <param name="Permissoes">As classes de dado que quem consulta pode ver.</param>
internal sealed record DadosAnalisadosLidos(RespostasAnalisadas Respostas, IReadOnlyList<CalculadosDaPessoa> Calculados,
    IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> Rotulos, IPermissoesDaProjecao Permissoes)
{
    /// <summary>Os dados como quem consulta os recebe: o que não pode ver é indicado sem o valor.</summary>
    internal IReadOnlyList<DadoAnalisadoDto> ComoAparecem(IEnumerable<ItemDeRespostaDto> itens) =>
        [.. itens.Select(item => Dado(item, Permissoes.ItemSai(item)))];

    private static DadoAnalisadoDto Dado(ItemDeRespostaDto item, bool acessoPermitido) => new(item.DadoCodigo, item.Rotulo, item.Descricao,
        item.Tipo, item.Componente, SemAcesso: !acessoPermitido, acessoPermitido ? item.Valor : null);
}
