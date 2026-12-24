namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O que a lista e o detalhe mostram de uma pessoa candidata num curso, num cálculo da classificação registrado, com a proteção de cada
/// campo. O campo que quem consulta não pode ver não vem na resposta (ADR-0153). Nunca traz o CPF.
/// </summary>
public abstract record PessoaNoCalculoDto
{
    public required Guid InscricaoId { get; init; }
    public required string? NumeroInscricao { get; init; }

    /// <summary>
    /// O nome social, quando a pessoa o preferiu. Não vem para quem não pode consultar dados identificadores, ou dados sensíveis quando
    /// alguma versão publicada do processo classificou o nome como sensível.
    /// </summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Identificador)]
    public string? Nome { get; init; }

    /// <summary>1 para a 1ª opção de curso, 2 para a 2ª.</summary>
    public required int Opcao { get; init; }

    public required bool Eliminada { get; init; }

    /// <summary>A posição entre todas as pessoas do curso, com a 1ª e a 2ª opção juntas; nula para quem foi eliminado.</summary>
    public required int? Posicao { get; init; }

    /// <summary>Nula para quem foi eliminado, como a nota sem o acréscimo e o próprio acréscimo.</summary>
    public required decimal? NotaFinal { get; init; }

    public required decimal? NotaSemAcrescimo { get; init; }
    public required bool? AcrescimoAplicado { get; init; }

    /// <summary>
    /// Como a pessoa ficou no curso. Não vem para quem não pode consultar dados sensíveis, como as modalidades, a vaga, as colocações na
    /// lista de espera e o desempate.
    /// </summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    public CodigoComRotulo<SituacaoNoCurso>? Situacao { get; init; }

    /// <summary>As modalidades em que concorre no curso, na ordem de ocupação do edital que o cálculo leu.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    public IReadOnlyList<ModalidadeDaPessoaNoCalculoDto>? Modalidades { get; init; }

    /// <summary>A vaga ocupada neste curso; nula quando não ocupou nenhuma.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    public VagaDaPessoaNoCalculoDto? Vaga { get; init; }

    /// <summary>Uma por modalidade em que espera vaga; vazia para todos no cálculo que parou por empate.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    public IReadOnlyList<ColocacaoNaListaDeEsperaDto>? ColocacoesNaListaDeEspera { get; init; }

    /// <summary>
    /// O critério do edital que pôs a pessoa abaixo da que está na posição anterior do curso, mesmo que o filtro esconda a anterior; nulo
    /// quando foi a nota que as separou, no empate sem critério e para quem foi eliminado.
    /// </summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    public DesempateDaPessoaDto? Desempate { get; init; }

    /// <summary>O número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; nulo sem empate.</summary>
    public required int? EmpateSemCriterio { get; init; }

    /// <summary>Uma por edição do ENEM que a pessoa indicou; vazia para quem não foi eliminado.</summary>
    public required IReadOnlyList<EliminacaoNaEdicaoDto> CausasDaEliminacao { get; init; }

    /// <summary>Sem o nome, a modalidade nem as notas, que não podem sair em registro nem em mensagem.</summary>
    public sealed override string ToString() => $"{GetType().Name} {InscricaoId}";
}

/// <summary>Uma pessoa candidata na lista das pessoas de um curso.</summary>
public sealed record PessoaDoCalculoDto : PessoaNoCalculoDto;

public sealed record ModalidadeDaPessoaNoCalculoDto(string Codigo, string Nome);

/// <summary>A vaga que a pessoa ocupou num curso.</summary>
/// <param name="ModalidadeDaVaga">A modalidade a que a vaga pertence.</param>
/// <param name="ModalidadeUtilizada">A modalidade pela qual a pessoa a ocupou.</param>
/// <param name="Remanejada">Se as duas são diferentes.</param>
public sealed record VagaDaPessoaNoCalculoDto(
    ModalidadeDaPessoaNoCalculoDto ModalidadeDaVaga, ModalidadeDaPessoaNoCalculoDto ModalidadeUtilizada, bool Remanejada);

/// <param name="Colocacao">A partir de 1, na lista de espera da modalidade.</param>
public sealed record ColocacaoNaListaDeEsperaDto(ModalidadeDaPessoaNoCalculoDto Modalidade, int Colocacao);

/// <summary>Um critério de desempate do edital que separou duas pessoas com a mesma nota.</summary>
/// <param name="Codigo">O da regra de desempate.</param>
/// <param name="Rotulo">O que a regra prioriza.</param>
/// <param name="Area">A área do ENEM que separou as duas; nula quando a regra não compara as áreas.</param>
public sealed record DesempateDaPessoaDto([property: AceitaCodigosDe<RegraDeDesempate>] string Codigo, string Rotulo, AreaDoEnemNoCalculoDto? Area);

/// <param name="Rotulo">O nome da área no edital que o cálculo leu.</param>
public sealed record AreaDoEnemNoCalculoDto(string Codigo, string Rotulo);

/// <summary>Por que uma edição do ENEM não serviu à pessoa eliminada.</summary>
/// <param name="ZeroPorAusencia">Se o zero da Redação vem da ausência nessa prova, e não de uma nota obtida.</param>
/// <param name="Causas">A falta em dia de prova primeiro; as demais na ordem das regras do edital.</param>
public sealed record EliminacaoNaEdicaoDto(string Edicao, bool ZeroPorAusencia, IReadOnlyList<CausaDaEliminacaoDto> Causas);

/// <param name="Codigo">O da regra de eliminação do edital, ou <c>SEM_RESULTADO</c> quando o INEP não devolveu resultado da edição.</param>
/// <param name="Rotulo">O que a regra faz, sem os números do edital.</param>
/// <param name="Descricao">A causa com os números que o edital declara, como «Nota abaixo de 400 em Redação».</param>
public sealed record CausaDaEliminacaoDto(string Codigo, string Rotulo, string Descricao);
