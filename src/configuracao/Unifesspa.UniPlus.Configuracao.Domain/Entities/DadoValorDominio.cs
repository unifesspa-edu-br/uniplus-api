namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Um valor do conjunto fechado de um <see cref="DadoCandidato"/> categórico
/// <b>estático</b> (ADR-0116) — ex.: <c>PRETA</c> dentro de <c>COR_RACA</c>. Carrega
/// a descrição por valor que orienta a escolha do candidato quando o dado pai é
/// <see cref="Enums.OrigemDado.Declarado"/> (requisito de acessibilidade/clareza).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="EntityBase"/> puro (sem soft-delete): assim como o
/// <see cref="DadoCandidato"/> pai, é desativado, nunca apagado.
/// </para>
/// <para>
/// Fora do seed do dado de sistema, só nasce por <see cref="DadoCandidato.AdicionarValorDominio"/> — o único que
/// conhece a <see cref="DadoCandidato.Origem"/> do pai (para exigir descrição) e os
/// irmãos já adicionados (para a unicidade do <see cref="Codigo"/>). Por isso a
/// validação de negócio vive no agregado pai; esta factory só recusa o que nenhum
/// contexto de negócio tornaria válido (Guid vazio, código em branco).
/// </para>
/// </remarks>
public sealed class DadoValorDominio : EntityBase, IFilhoDeAgregado
{
    /// <summary>Tamanho máximo do <see cref="Codigo"/> — mesmo teto de <c>CodigoDadoCandidato</c>.</summary>
    public const int CodigoMaxLength = 50;

    /// <summary>Tamanho máximo da <see cref="Descricao"/> — mais curta que a do <c>DadoCandidato</c> pai (1000), por ser um rótulo de valor, não um parágrafo.</summary>
    public const int DescricaoMaxLength = 500;

    /// <summary>Tamanho máximo da <see cref="Orientacao"/>: uma ou duas frases sob a opção.</summary>
    public const int OrientacaoMaxLength = 500;

    public Guid DadoCandidatoId { get; private set; }
    public string Codigo { get; private set; } = string.Empty;
    public string? Descricao { get; private set; }

    /// <summary>
    /// O que o candidato precisa saber sobre esta opção, mostrado abaixo dela; a
    /// <see cref="Descricao"/> é o nome curto da opção.
    /// </summary>
    public string? Orientacao { get; private set; }
    public int Ordem { get; private set; }
    public bool Ativo { get; private set; }

    Type IFilhoDeAgregado.TipoDoDono => typeof(DadoCandidato);

    Guid IFilhoDeAgregado.DonoId => DadoCandidatoId;

    private DadoValorDominio()
    {
    }

    /// <summary>
    /// Materializa um valor já validado pelo agregado pai (<see cref="DadoCandidato"/>).
    /// Os únicos guardas aqui são os que nenhum contexto de negócio tornaria válidos —
    /// a validação de negócio (unicidade, descrição obrigatória, coerência com o
    /// domínio do pai) é responsabilidade exclusiva de
    /// <see cref="DadoCandidato.AdicionarValorDominio"/>.
    /// </summary>
    internal static DadoValorDominio Criar(
        Guid dadoCandidatoId, string codigo, string? descricao, int ordem, bool ativo, string? orientacao = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentOutOfRangeException.ThrowIfEqual(dadoCandidatoId, Guid.Empty);

        return new DadoValorDominio
        {
            DadoCandidatoId = dadoCandidatoId,
            Codigo = codigo,
            Descricao = descricao,
            Orientacao = orientacao,
            Ordem = ordem,
            Ativo = ativo,
        };
    }

    /// <summary>Muda o estado do valor; a decisão (e a recusa) é do agregado pai.</summary>
    internal void DefinirAtivo(bool ativo) => Ativo = ativo;

    /// <summary>Corrige os textos do valor; o <see cref="Codigo"/> não muda e a validação é do agregado pai.</summary>
    internal void CorrigirTextos(string? descricao, string? orientacao)
    {
        Descricao = descricao;
        Orientacao = orientacao;
    }

    /// <summary>Move o valor para a posição que o agregado pai decidiu para a lista inteira.</summary>
    internal void DefinirOrdem(int ordem) => Ordem = ordem;
}
