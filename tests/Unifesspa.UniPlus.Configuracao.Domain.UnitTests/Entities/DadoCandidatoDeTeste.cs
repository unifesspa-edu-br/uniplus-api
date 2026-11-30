namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>O dado do candidato válido que os testes de domínio do catálogo variam um campo por vez.</summary>
internal static class DadoCandidatoDeTeste
{
    internal const string BindingCorRaca = "CAMPO_FORMULARIO:COR_RACA";
    internal const string PontoResolucaoInscricao = "INSCRICAO";
    internal const string Finalidade = "Enquadramento na reserva de vagas.";
    internal const string Descricao = "Cor ou raça que o candidato declara.";

    internal static readonly DescritivoDoDado Descritivo = new("COR_RACA", "Cor ou raça", Descricao);

    internal static readonly DefinicaoDoDado Definicao = new(
        TipoDoDado.Opcao,
        QuantidadeDeValores.ValorUnico,
        FonteValoresDado.Catalogo,
        null,
        PontoResolucaoInscricao,
        EscopoDado.Candidato,
        ClassificacaoDeProtecao.Sensivel,
        Finalidade,
        HipoteseLegalTratamento.CumprimentoObrigacaoLegal);

    /// <summary>O dado válido de <see cref="Descritivo"/> e <see cref="Definicao"/>; cada teste varia só o que importa a ele.</summary>
    internal static Result<DadoCandidato> Criar(
        DescritivoDoDado? descritivo = null,
        DefinicaoDoDado? definicao = null,
        OrigemDado origem = OrigemDado.Declarado,
        string binding = BindingCorRaca,
        bool sistema = false) =>
        CriacaoDoDado.Criar(descritivo ?? Descritivo, origem, binding, definicao ?? Definicao, sistema: sistema);
}
