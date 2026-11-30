namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Dados de cada pessoa da composição familiar.</summary>
internal static class DadosDaFamiliaSeed
{
    private static Guid SeedId(int numero) => Guid.Parse($"fa700000-0000-7000-8000-{numero:D12}");

    internal static IReadOnlyList<DadoCandidatoSeedItem> Itens { get; } =
    [
        Declarado(69, "CATEGORIA_RENDA_MEMBRO_FAMILIA", "Categoria de renda", "Fontes de renda do membro da família.", TipoDoDado.Opcao) with { Cardinalidade = QuantidadeDeValores.VariosValores, FonteValores = FonteValoresDado.Catalogo },
        Declarado(70, "DATA_NASCIMENTO_MEMBRO_FAMILIA", "Data de nascimento", "Data de nascimento do membro da família.", TipoDoDado.Data),
        Declarado(71, "RENDA_BRUTA_MENSAL_MEMBRO_FAMILIA", "Renda bruta mensal", "Renda bruta mensal do membro da família.", TipoDoDado.Numerico),
        Declarado(72, "DECLARA_IRPF_MEMBRO_FAMILIA", "Declara imposto de renda", "Se o membro da família declara imposto de renda.", TipoDoDado.SimOuNao),
        Declarado(73, "DESEMPREGADO_ULTIMOS_3_MESES_MEMBRO_FAMILIA", "Desempregado nos últimos três meses", "Se o membro da família esteve desempregado nos últimos três meses.", TipoDoDado.SimOuNao),
        Declarado(74, "NOME_MEMBRO_FAMILIA", "Nome", "Nome do membro da família.", TipoDoDado.Texto) with { Formato = FormatoTexto.NomePessoa },
        Declarado(75, "CPF_MEMBRO_FAMILIA", "CPF", "CPF do membro da família.", TipoDoDado.Texto) with { ClassificacaoProtecao = ClassificacaoDeProtecao.Identificador, Formato = FormatoTexto.Cpf },
        new(SeedId(76), "IDADE_MEMBRO_FAMILIA", "Idade", "Idade em anos completos do membro da família, calculada a partir da data de nascimento.",
            TipoDoDado.Numerico, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, null, PontoDeResolucaoDaInscricao.Codigo,
            "ATRIBUTO_CANDIDATO:IDADE_MEMBRO_FAMILIA", ClassificacaoDeProtecao.Pessoal, DadoCandidatoSeed.FinalidadeComposicaoFamiliar, EscopoDado.MembroGrupo),
    ];

    private static DadoCandidatoSeedItem Declarado(int id, string codigo, string nome, string descricao, TipoDoDado tipo) =>
        new(SeedId(id), codigo, nome, descricao, tipo, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, null,
            PontoDeResolucaoDaInscricao.Codigo, $"CAMPO_FORMULARIO:{codigo}", ClassificacaoDeProtecao.Pessoal,
            DadoCandidatoSeed.FinalidadeComposicaoFamiliar, EscopoDado.MembroGrupo);
}
