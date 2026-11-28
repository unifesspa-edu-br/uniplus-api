namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma condição do gatilho DNF de um <see cref="DocumentoExigido"/> (Story #554, PR #896) —
/// a forma <b>relacional</b> (linha com ordinal de cláusula) da tripla
/// <c>{ Fato, Operador, Valor }</c> de <see cref="Regras.ValueObjects.CondicaoDnf"/>. Agrupadas por
/// <see cref="Clausula"/> (OU entre cláusulas, E dentro — mesma convenção de
/// <c>PredicadoDnf.CriarDeCondicoesAgrupadas</c>), formam o predicado que decide se a
/// exigência se aplica a um candidato. <c>EntityBase</c> puro — filha de
/// <see cref="DocumentoExigido"/>, substituível por inteiro junto com o mesmo
/// <c>PUT {id}/documentos-exigidos</c> da PR #895.
/// </summary>
public sealed class CondicaoGatilho : EntityBase
{
    public Guid DocumentoExigidoId { get; private set; }

    /// <summary>Ordinal da cláusula — OU entre cláusulas, E dentro da mesma cláusula.</summary>
    public int Clausula { get; private set; }

    /// <summary>Posição da condição dentro da alternativa, na ordem em que foi declarada.</summary>
    public int Posicao { get; private set; }

    public string Fato { get; private set; } = string.Empty;

    public Operador Operador { get; private set; }

    public JsonElement Valor { get; private set; }

    private CondicaoGatilho() { }

    /// <summary>
    /// Cria a condição validando a <b>forma</b> via <see cref="CondicaoDnf.Criar"/> (mesma
    /// checagem que qualquer outro consumidor de <c>PredicadoDnf</c> já usa — fato não
    /// vazio, operador reconhecido, valor coerente com o operador). A validação
    /// <b>semântica</b> (fato no vocabulário fechado, operador × domínio, valor × domínio,
    /// integridade referencial contra o atendimento especializado do processo — CA-02/CA-03) é do
    /// <c>Unifesspa.UniPlus.Regras.Services.PredicadoDnfValidador</c>, resolvido pela Application, que
    /// tem acesso ao vocabulário cross-módulo e ao atendimento especializado do processo — nunca aqui.
    /// </summary>
    public static Result<CondicaoGatilho> Criar(int clausula, string fato, Operador operador, JsonElement valor)
    {
        if (clausula < 0)
        {
            return Result<CondicaoGatilho>.Failure(new DomainError(
                "CondicaoGatilho.ClausulaInvalida", "O ordinal da cláusula não pode ser negativo."));
        }

        Result<CondicaoDnf> condicao = CondicaoDnf.Criar(fato, operador, valor);

        return condicao.IsFailure
            ? Result<CondicaoGatilho>.Failure(condicao.Error!)
            : Result<CondicaoGatilho>.Success(DaCondicao(clausula, condicao.Value!));
    }

    private static CondicaoGatilho DaCondicao(int clausula, CondicaoDnf condicao) => new()
    {
        Clausula = clausula,
        Fato = condicao.Fato,
        Operador = condicao.Operador,
        Valor = condicao.Valor,
    };

    internal void VincularDocumentoExigido(Guid documentoExigidoId, int posicao)
    {
        DocumentoExigidoId = documentoExigidoId;
        Posicao = posicao;
    }

    /// <summary>
    /// Reconstrói o VO já validado — a forma foi provada em <see cref="Criar"/>, nunca
    /// revalidada aqui (mesmo espírito de <c>CondicaoDnf</c> na reidratação).
    /// </summary>
    internal CondicaoDnf ParaCondicaoDnf() => CondicaoDnf.Criar(Fato, Operador, Valor).Value!;
}
