namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um curso que a pessoa escolheu, com o que o cálculo concluiu sobre ela nele.</summary>
public sealed record CursoDaInscricaoAvaliadaDto
{
    /// <summary>O curso, com o identificador que o apontamento de erro pede.</summary>
    public required Guid OfertaCursoOrigemId { get; init; }

    /// <summary>1 para a 1ª opção, 2 para a 2ª.</summary>
    public required int Opcao { get; init; }

    /// <summary>O nome do curso.</summary>
    public required string Nome { get; init; }

    /// <summary>Se a pessoa foi eliminada neste curso.</summary>
    public required bool Eliminada { get; init; }

    /// <summary>A posição entre todas as pessoas do curso, com a 1ª e a 2ª opção juntas; nula para quem foi eliminado.</summary>
    public required int? Posicao { get; init; }

    /// <summary>Nula para quem foi eliminado, como a nota sem o acréscimo e o próprio acréscimo.</summary>
    public required decimal? NotaFinal { get; init; }

    public required decimal? NotaSemAcrescimo { get; init; }
    public required bool? AcrescimoAplicado { get; init; }

    /// <summary>Como a pessoa ficou no curso.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.participacoes_na_classificacao.situacao")]
    public CodigoComRotulo<SituacaoNoCurso>? Situacao { get; init; }

    /// <summary>As modalidades em que concorre no curso, na ordem de ocupação do edital que o cálculo leu.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.participacoes_na_classificacao.modalidades")]
    public IReadOnlyList<ModalidadeDaPessoaNoCalculoDto>? Modalidades { get; init; }

    /// <summary>A vaga ocupada neste curso; nula quando não ocupou nenhuma.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.classificados_nas_vagas.modalidade_utilizada")]
    public VagaDaPessoaNoCalculoDto? Vaga { get; init; }

    /// <summary>Uma por modalidade em que espera vaga; vazia para todos no cálculo que parou por empate.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.colocacoes_na_lista_de_espera.modalidade")]
    public IReadOnlyList<ColocacaoNaListaDeEsperaDto>? ColocacoesNaListaDeEspera { get; init; }

    /// <summary>
    /// O critério do edital que pôs a pessoa abaixo da que está na posição anterior do curso; nulo quando foi a nota que as separou, no
    /// empate sem critério e para quem foi eliminado.
    /// </summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.participacoes_na_classificacao.criterio_desempate_codigo")]
    public DesempateDaPessoaDto? Desempate { get; init; }

    /// <summary>O número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; nulo sem empate.</summary>
    public required int? EmpateSemCriterio { get; init; }

    /// <summary>Uma por edição do ENEM que a pessoa indicou; vazia para quem não foi eliminado neste curso.</summary>
    public required IReadOnlyList<EliminacaoNaEdicaoDto> Causas { get; init; }

    /// <summary>
    /// Uma por edição do ENEM que a pessoa indicou, em ordem de edição, com as notas por área. Vem na consulta de uma inscrição e no
    /// recurso contra a classificação, não na lista.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EdicaoDaPessoaNoCalculoDto>? Edicoes { get; init; }

    internal static CursoDaInscricaoAvaliadaDto De(
        Guid ofertaCursoOrigemId, string nomeDoCurso, PessoaDoCalculoDto pessoa, IReadOnlyList<EdicaoDaPessoaNoCalculoDto>? edicoes) =>
        ComOQueRevelaAModalidade(new()
        {
            OfertaCursoOrigemId = ofertaCursoOrigemId,
            Opcao = pessoa.Opcao,
            Nome = nomeDoCurso,
            Eliminada = pessoa.Eliminada,
            Posicao = pessoa.Posicao,
            NotaFinal = pessoa.NotaFinal,
            NotaSemAcrescimo = pessoa.NotaSemAcrescimo,
            AcrescimoAplicado = pessoa.AcrescimoAplicado,
            EmpateSemCriterio = pessoa.EmpateSemCriterio,
            Causas = pessoa.CausasDaEliminacao,
            Edicoes = edicoes,
        }, pessoa);

    private static CursoDaInscricaoAvaliadaDto ComOQueRevelaAModalidade(CursoDaInscricaoAvaliadaDto curso, PessoaDoCalculoDto pessoa) =>
        curso with
        {
            Situacao = pessoa.Situacao,
            Modalidades = pessoa.Modalidades,
            Vaga = pessoa.Vaga,
            ColocacoesNaListaDeEspera = pessoa.ColocacoesNaListaDeEspera,
            Desempate = pessoa.Desempate,
        };

    /// <summary>Sem as notas nem a modalidade, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"{nameof(CursoDaInscricaoAvaliadaDto)} {Opcao}";
}
