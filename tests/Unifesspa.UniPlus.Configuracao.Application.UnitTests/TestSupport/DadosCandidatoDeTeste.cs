namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Dados do catálogo válidos, cadastrados pelo administrador, para os cenários de leitura.</summary>
internal static class DadosCandidatoDeTeste
{
    public const string Codigo = "DADO_DE_TESTE";

    public static DadoCandidato Declarado(
        TipoDoDado dominio,
        QuantidadeDeValores cardinalidade = QuantidadeDeValores.ValorUnico,
        FonteValoresDado? fonteValores = null,
        ComponenteDeExibicao? componenteExibicao = null) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(Codigo, "Dado de teste", "Descrição do dado.", componenteExibicao),
            new DefinicaoDoDado(dominio, cardinalidade, fonteValores, dominio == TipoDoDado.Texto ? FormatoTexto.Livre : null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Verificação dos requisitos do processo seletivo.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
}
