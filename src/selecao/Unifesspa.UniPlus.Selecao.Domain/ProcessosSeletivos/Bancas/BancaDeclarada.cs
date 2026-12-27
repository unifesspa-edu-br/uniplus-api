namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma banca da fase ou da etapa como foi declarada: a posição dela na lista, a posição entre as do mesmo tipo, a cópia do tipo
/// e a regra de deliberação. As regras decidem pela cópia, e as mensagens citam a banca pelo rótulo do tipo e pela posição.
/// </summary>
/// <param name="Posicao">A posição da banca na lista da fase ou da etapa, a que o campo da recusa aponta.</param>
/// <param name="PosicaoNoTipo">A posição da banca entre as do mesmo tipo, a partir de 1.</param>
/// <param name="Tipo">A cópia do tipo de banca que a banca guarda.</param>
/// <param name="Regra">Nula enquanto o rascunho não a declara.</param>
public sealed record BancaDeclarada(int Posicao, int PosicaoNoTipo, TipoDeBancaCopiado Tipo, RegraDeDeliberacao? Regra, ConsequenciaDoDescumprimento? ConsequenciaDaAusencia = null)
{
    /// <summary>Identificador da banca declarada.</summary>
    public Guid Id { get; init; }

    public CriterioDeAtribuicaoDoRecurso? CriterioDeAtribuicaoDoRecurso { get; init; }

    public FormaDeAtribuicaoAosAvaliadores? FormaDeAtribuicaoAosAvaliadores { get; init; }

    public bool? ImpedeQuemAvaliouDeJulgarORecurso { get; init; }

    public bool? PresidenciaPodeRedesignarRecurso { get; init; }

    public BancaQueJulgaORecurso? BancaQueJulgaORecurso { get; init; }

    /// <summary>A chave local que identifica a banca no processo.</summary>
    public ChaveLocal Chave { get; init; }

    /// <summary>Os códigos das categorias de candidatos atendidos; uma lista vazia atende todas.</summary>
    public IReadOnlyList<string> CandidatosAtendidos { get; init; } = [];

    /// <summary>Como o edital entrega os recursos ou cadastros a quem atua na banca; sem declaração, ninguém assume.</summary>
    public DistribuicaoDosCadastrosDaBanca Distribuicao { get; init; } = DistribuicaoDosCadastrosDaBanca.NaoDeclarada;

    /// <summary>Como as mensagens citam a banca: o rótulo fixo do tipo e a posição entre as do mesmo tipo.</summary>
    public string Citacao => $"{Tipo.Codigo.Rotulo()} {PosicaoNoTipo}";

    /// <summary>Se a banca decide por ato individual sem declarar a votação usada no julgamento do recurso.</summary>
    public bool SemVotacaoDoRecurso => Regra is { AtoIndividualSemVotacao: true };

    /// <summary>Se a banca decide por ato individual e julga recurso, pelo papel, sem declarar a votação dele.</summary>
    public bool JulgaRecursoSemVotacao => Tipo.JulgaRecurso && SemVotacaoDoRecurso;

    internal static IReadOnlyList<BancaDeclarada> De(IReadOnlyList<(TipoDeBancaCopiado Tipo, RegraDeDeliberacao? Regra)> bancas) =>
        De([.. bancas.Select(static banca => (banca.Tipo, banca.Regra, (ConsequenciaDoDescumprimento?)null))]);

    internal static IReadOnlyList<BancaDeclarada> De(IReadOnlyList<(TipoDeBancaCopiado Tipo, RegraDeDeliberacao? Regra, ConsequenciaDoDescumprimento? Consequencia)> bancas)
    {
        IReadOnlyList<int> posicoes = PosicaoDasBancasNoTipo.Calcular(bancas.Select(static banca => banca.Tipo.Codigo));

        return [.. bancas.Select((banca, posicao) => new BancaDeclarada(posicao, posicoes[posicao], banca.Tipo, banca.Regra, banca.Consequencia))];
    }
}
