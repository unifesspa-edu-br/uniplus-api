namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O seed dos dados de sistema: as regras padrão, a origem, o ponto de resolução, a cardinalidade,
/// os valores de domínio dos categóricos estáticos e o roster independente da ADR-0111/ADR-0116.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class DadoCandidatoSementeDosEixosTests
{
    // Expectativa literal declarada aqui — independente de DadoCandidatoSeed.Itens.
    // Falha se a fonte do seed divergir da autoridade da ADR (código, id fixo,
    // domínio, origem, cardinalidade, ponto de resolução, binding ou valores),
    // não apenas se a migration divergir da fonte.
    private static readonly (string Codigo, string IdSufixo, TipoDoDado Dominio, OrigemDado Origem, QuantidadeDeValores Cardinalidade, string Binding, string PontoResolucao)[] DadosEsperados =
    [
        ("COR_RACA", "001", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:COR_RACA", "INSCRICAO"),
        ("QUILOMBOLA", "002", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:QUILOMBOLA", "INSCRICAO"),
        ("PCD", "003", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:PCD", "INSCRICAO"),
        ("EGRESSO_ESCOLA_PUBLICA", "004", TipoDoDado.SimOuNao, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "REGRA_DE_CALCULO:EGRESSO_ESCOLA_PUBLICA", "INSCRICAO"),
        ("RENDA_PER_CAPITA", "005", TipoDoDado.Numerico, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:RENDA_PER_CAPITA", "INSCRICAO"),
        ("FAIXA_ETARIA", "006", TipoDoDado.Numerico, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:FAIXA_ETARIA", "INSCRICAO"),
        ("IDADE_NA_DATA_DO_ENVIO", "085", TipoDoDado.Numerico, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO", "INSCRICAO"),
        ("SEXO", "007", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:SEXO", "INSCRICAO"),
        ("MODALIDADE", "008", TipoDoDado.Opcao, OrigemDado.Calculado, QuantidadeDeValores.VariosValores, "REGRA_DE_CALCULO:MODALIDADE", "INSCRICAO"),
        ("CONDICAO_ATENDIMENTO", "009", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.VariosValores, "CAMPO_FORMULARIO:CONDICAO_ATENDIMENTO", "INSCRICAO"),
        ("NACIONALIDADE", "010", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NACIONALIDADE", "INSCRICAO"),
        ("TIPO_DEFICIENCIA", "011", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.VariosValores, "CAMPO_FORMULARIO:TIPO_DEFICIENCIA", "INSCRICAO"),
        ("BAIXA_RENDA", "012", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:BAIXA_RENDA", "INSCRICAO"),
        ("CONCORRER_PCD", "013", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CONCORRER_PCD", "INSCRICAO"),
        ("CONCORRER_EP", "014", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CONCORRER_EP", "INSCRICAO"),
        ("CONCORRER_PPI", "015", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CONCORRER_PPI", "INSCRICAO"),
        ("CONCORRER_Q", "016", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CONCORRER_Q", "INSCRICAO"),
        ("CONCORRER_RENDA", "017", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CONCORRER_RENDA", "INSCRICAO"),
        ("ENDERECO_RESIDENCIAL", "018", TipoDoDado.Endereco, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:ENDERECO_RESIDENCIAL", "INSCRICAO"),
        ("DATA_NASCIMENTO", "019", TipoDoDado.Data, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DATA_NASCIMENTO", "INSCRICAO"),
        ("UF_RESIDENCIA", "020", TipoDoDado.Opcao, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:UF_RESIDENCIA", "INSCRICAO"),
        ("MUNICIPIO_RESIDENCIA", "021", TipoDoDado.Opcao, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:MUNICIPIO_RESIDENCIA", "INSCRICAO"),
        ("MODALIDADE_CONVOCACAO", "022", TipoDoDado.Opcao, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "CLASSIFICACAO:MODALIDADE_CONVOCACAO", "RESULTADO_FINAL"),
        ("MAIOR_IDADE_MEMBRO_FAMILIA", "023", TipoDoDado.SimOuNao, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:MAIOR_IDADE_MEMBRO_FAMILIA", "INSCRICAO"),
        ("SEM_RENDA_MEMBRO_FAMILIA", "024", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:SEM_RENDA_MEMBRO_FAMILIA", "INSCRICAO"),
        ("SOB_GUARDA_MEMBRO_FAMILIA", "025", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:SOB_GUARDA_MEMBRO_FAMILIA", "INSCRICAO"),
        ("PARENTESCO_MEMBRO_FAMILIA", "026", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:PARENTESCO_MEMBRO_FAMILIA", "INSCRICAO"),
        ("NOME", "027", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NOME", "INSCRICAO"),
        ("DESEJA_NOME_SOCIAL", "028", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DESEJA_NOME_SOCIAL", "INSCRICAO"),
        ("NOME_SOCIAL", "029", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NOME_SOCIAL", "INSCRICAO"),
        ("CPF", "030", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CPF", "INSCRICAO"),
        ("RG_NUMERO", "031", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RG_NUMERO", "INSCRICAO"),
        ("RG_ORGAO_EMISSOR", "032", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RG_ORGAO_EMISSOR", "INSCRICAO"),
        ("RG_DATA_EMISSAO", "033", TipoDoDado.Data, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RG_DATA_EMISSAO", "INSCRICAO"),
        ("NOME_MAE", "036", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NOME_MAE", "INSCRICAO"),
        ("NOME_PAI", "037", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NOME_PAI", "INSCRICAO"),
        ("ESTADO_CIVIL", "038", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:ESTADO_CIVIL", "INSCRICAO"),
        ("EMAIL", "039", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:EMAIL", "INSCRICAO"),
        ("TELEFONE", "040", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:TELEFONE", "INSCRICAO"),
        ("RG_UF", "041", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RG_UF", "INSCRICAO"),
        ("NATURALIDADE_UF", "042", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NATURALIDADE_UF", "INSCRICAO"),
        ("NATURALIDADE_MUNICIPIO", "043", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NATURALIDADE_MUNICIPIO", "INSCRICAO"),
        ("TIPO_ENDERECO", "044", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:TIPO_ENDERECO", "INSCRICAO"),
        ("NOME_COMUNIDADE", "045", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NOME_COMUNIDADE", "INSCRICAO"),
        ("FORMA_CONCLUSAO_EM", "046", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:FORMA_CONCLUSAO_EM", "INSCRICAO"),
        ("ONDE_CURSOU_EM", "047", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:ONDE_CURSOU_EM", "INSCRICAO"),
        ("RENDA_ATE_UM_SALARIO_MINIMO_E_MEIO", "048", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RENDA_ATE_UM_SALARIO_MINIMO_E_MEIO", "SOLICITACAO_ISENCAO"),
        ("EDICOES_DO_ENEM", "049", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.VariosValores, "CAMPO_FORMULARIO:EDICOES_DO_ENEM", "INSCRICAO"),
        ("INDIGENA", "050", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:INDIGENA", "INSCRICAO"),
        ("PASSAPORTE_NUMERO", "051", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:PASSAPORTE_NUMERO", "INSCRICAO"),
        ("RNM_NUMERO", "052", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RNM_NUMERO", "INSCRICAO"),
        ("RECURSO_ACESSIBILIDADE", "053", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.VariosValores, "CAMPO_FORMULARIO:RECURSO_ACESSIBILIDADE", "INSCRICAO"),
        ("OPTOU_PELAS_COTAS_DA_LEI", "054", TipoDoDado.SimOuNao, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "REGRA_DE_CALCULO:OPTOU_PELAS_COTAS_DA_LEI", "INSCRICAO"),
        ("CONCORRER_VAGA_POR_ACRESCIMO", "055", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CONCORRER_VAGA_POR_ACRESCIMO", "INSCRICAO"),
        ("RG_ORGAO_EMISSOR_OUTRO", "056", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RG_ORGAO_EMISSOR_OUTRO", "INSCRICAO"),
        ("SEXO_CIVIL", "057", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:SEXO_CIVIL", "INSCRICAO"),
        ("IDENTIDADE_GENERO", "058", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:IDENTIDADE_GENERO", "INSCRICAO"),
        ("ORIENTACAO_SEXUAL", "059", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:ORIENTACAO_SEXUAL", "INSCRICAO"),
        ("MODALIDADE_SEGUNDA_OPCAO", "060", TipoDoDado.Opcao, OrigemDado.Calculado, QuantidadeDeValores.VariosValores, "ATRIBUTO_CANDIDATO:MODALIDADE_SEGUNDA_OPCAO", "INSCRICAO"),
        ("CIDADE_DE_PROVA", "061", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CIDADE_DE_PROVA", "INSCRICAO"),
        ("CATEGORIA_RENDA_MEMBRO_FAMILIA", "069", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.VariosValores, "CAMPO_FORMULARIO:CATEGORIA_RENDA_MEMBRO_FAMILIA", "INSCRICAO"),
        ("DATA_NASCIMENTO_MEMBRO_FAMILIA", "070", TipoDoDado.Data, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DATA_NASCIMENTO_MEMBRO_FAMILIA", "INSCRICAO"),
        ("RENDA_BRUTA_MENSAL_MEMBRO_FAMILIA", "071", TipoDoDado.Numerico, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:RENDA_BRUTA_MENSAL_MEMBRO_FAMILIA", "INSCRICAO"),
        ("DECLARA_IRPF_MEMBRO_FAMILIA", "072", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DECLARA_IRPF_MEMBRO_FAMILIA", "INSCRICAO"),
        ("DESEMPREGADO_ULTIMOS_3_MESES_MEMBRO_FAMILIA", "073", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DESEMPREGADO_ULTIMOS_3_MESES_MEMBRO_FAMILIA", "INSCRICAO"),
        ("NOME_MEMBRO_FAMILIA", "074", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:NOME_MEMBRO_FAMILIA", "INSCRICAO"),
        ("CPF_MEMBRO_FAMILIA", "075", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CPF_MEMBRO_FAMILIA", "INSCRICAO"),
        ("IDADE_MEMBRO_FAMILIA", "076", TipoDoDado.Numerico, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:IDADE_MEMBRO_FAMILIA", "INSCRICAO"),
        ("DOCUMENTO_IDENTIFICACAO", "062", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DOCUMENTO_IDENTIFICACAO", "INSCRICAO"),
        ("DOCUMENTO_IDENTIFICACAO_NUMERO", "063", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DOCUMENTO_IDENTIFICACAO_NUMERO", "INSCRICAO"),
        ("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "064", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "INSCRICAO"),
        ("DOCUMENTO_IDENTIFICACAO_UF", "065", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DOCUMENTO_IDENTIFICACAO_UF", "INSCRICAO"),
        ("DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "066", TipoDoDado.Data, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "INSCRICAO"),
        ("CIN_VALIDADE_INDETERMINADA", "067", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CIN_VALIDADE_INDETERMINADA", "INSCRICAO"),
        ("CIN_DATA_VALIDADE", "068", TipoDoDado.Data, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CIN_DATA_VALIDADE", "INSCRICAO"),
        ("CIN_TEM_DATA_DE_VALIDADE", "084", TipoDoDado.SimOuNao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CIN_TEM_DATA_DE_VALIDADE", "INSCRICAO"),
        ("CIN_NUMERO", "083", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CIN_NUMERO", "INSCRICAO"),
        ("CIN_ORGAO_EMISSOR", "077", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CIN_ORGAO_EMISSOR", "INSCRICAO"),
        ("CNH_ORGAO_EMISSOR", "078", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CNH_ORGAO_EMISSOR", "INSCRICAO"),
        ("PASSAPORTE_ORGAO_EMISSOR", "079", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:PASSAPORTE_ORGAO_EMISSOR", "INSCRICAO"),
        ("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR", "080", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR", "INSCRICAO"),
        ("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR", "081", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR", "INSCRICAO"),
        ("IDENTIDADE_MILITAR_ORGAO_EMISSOR", "082", TipoDoDado.Opcao, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:IDENTIDADE_MILITAR_ORGAO_EMISSOR", "INSCRICAO"),
        ("VINCULO_ATIVO_GRADUACAO_UNIFESSPA", "086", TipoDoDado.SimOuNao, OrigemDado.Integracao, QuantidadeDeValores.ValorUnico, "INTEGRACAO:VINCULO_ATIVO_GRADUACAO_UNIFESSPA", "HABILITACAO"),
        ("IDADE_NO_ENVIO_DA_HABILITACAO", "087", TipoDoDado.Numerico, OrigemDado.Calculado, QuantidadeDeValores.ValorUnico, "ATRIBUTO_CANDIDATO:IDADE_NO_ENVIO_DA_HABILITACAO", "HABILITACAO"),
        ("EMAIL_GOOGLE_BANCA", "097", TipoDoDado.Texto, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "CAMPO_FORMULARIO:EMAIL_GOOGLE_BANCA", "HABILITACAO"),
    ];

    private readonly ConfiguracaoDbFixture _fixture;

    public DadoCandidatoSementeDosEixosTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Seed_ValidadeDaCin_DesativaPerguntaAntigaEAtivaNova()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        (await ctx.DadosCandidato.SingleAsync(static d => d.Codigo == "CIN_VALIDADE_INDETERMINADA")).Ativo.Should().BeFalse();
        (await ctx.DadosCandidato.SingleAsync(static d => d.Codigo == "CIN_TEM_DATA_DE_VALIDADE")).Ativo.Should().BeTrue();
    }

    [Fact(DisplayName = "Seed: as regras padrão dos derivados semeados passam pela conferência do catálogo")]
    public async Task Seed_RegrasPadrao_PassamPelaConferenciaDoCatalogo()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        List<DadoCandidato> dados = await ctx.DadosCandidato.AsNoTracking().Include(static f => f.ValoresDominioDeclarados).ToListAsync();
        List<PrecedenciaFase> precedencias = await ctx.PrecedenciasFase.AsNoTracking().ToListAsync();
        CatalogoDeDados catalogo = new(dados, precedencias);

        foreach (DadoCandidato derivado in dados.Where(static f => f.RegrasPadrao.Count > 0))
        {
            Result conferencia = ValidadorRegrasPadrao.Validar(derivado, RegraPadraoLida.DasGravadas(derivado.RegrasPadrao), catalogo);

            conferencia.IsSuccess.Should().BeTrue(
                $"a regra padrão semeada de '{derivado.Codigo}' tem de valer no catálogo — "
                + string.Join("; ", conferencia.Errors.Select(static e => e.Error.Message)));
        }
    }

    [Fact(DisplayName = "Origem: os calculados, inclusive os dados de idade do membro, são Derivado; o vínculo ativo de graduação vem de integração; os demais são Declarado (ADR-0116)")]
    public async Task Seed_OrigemReclassificadaConformeADR0116()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        List<DadoCandidato> dados = await ctx.DadosCandidato.AsNoTracking().Where(static f => f.SemeadoPeloSistema).ToListAsync();

        ConferirOrigemDosDados(dados);
    }

    private static void ConferirOrigemDosDados(List<DadoCandidato> dados)
    {
        string[] derivados = [.. dados
            .Where(f => f.Origem == OrigemDado.Calculado)
            .Select(f => f.Codigo)
            .OrderBy(c => c, StringComparer.Ordinal)];

        // MODALIDADE passou a Derivado: não é resposta do candidato, e sim resultado da avaliação
        // dos dados declarados contra as regras congeladas do processo (ADR-0116, emenda 2026-07-22).
        // O egresso de escola pública deriva das duas perguntas da origem escolar (UNI-REQ-0148).
        derivados.Should().Equal(
            "EGRESSO_ESCOLA_PUBLICA", "FAIXA_ETARIA", "IDADE_MEMBRO_FAMILIA", "IDADE_NA_DATA_DO_ENVIO", "IDADE_NO_ENVIO_DA_HABILITACAO", "MAIOR_IDADE_MEMBRO_FAMILIA", "MODALIDADE", "MODALIDADE_CONVOCACAO", "MODALIDADE_SEGUNDA_OPCAO",
            "MUNICIPIO_RESIDENCIA", "OPTOU_PELAS_COTAS_DA_LEI", "RENDA_PER_CAPITA", "UF_RESIDENCIA");
        ConferirDadosDaValidade(dados);
        dados.Where(f => f.Origem == OrigemDado.Integracao).Select(f => f.Codigo).Should().Equal("VINCULO_ATIVO_GRADUACAO_UNIFESSPA");
    }

    [Fact(DisplayName = "PontoResolucao: os dados de sistema resolvem na inscrição, exceto a modalidade da convocação, no resultado final, a renda do pedido de isenção, na solicitação de isenção, e o vínculo ativo de graduação, na habilitação")]
    public async Task Seed_PontoResolucaoInscricaoParaTodos()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        List<DadoCandidato> dados = await ctx.DadosCandidato.AsNoTracking().Where(static f => f.SemeadoPeloSistema).ToListAsync();

        dados.Where(static f => f.Codigo is not "MODALIDADE_CONVOCACAO" and not "RENDA_ATE_UM_SALARIO_MINIMO_E_MEIO" and not "VINCULO_ATIVO_GRADUACAO_UNIFESSPA" and not "IDADE_NO_ENVIO_DA_HABILITACAO" and not "EMAIL_GOOGLE_BANCA").Should().OnlyContain(static f => f.PontoResolucao == "INSCRICAO");
        dados.Single(static f => f.Codigo == "MODALIDADE_CONVOCACAO").PontoResolucao.Should().Be("RESULTADO_FINAL");
        dados.Single(static f => f.Codigo == "RENDA_ATE_UM_SALARIO_MINIMO_E_MEIO").PontoResolucao.Should().Be("SOLICITACAO_ISENCAO");
        dados.Single(static f => f.Codigo == "VINCULO_ATIVO_GRADUACAO_UNIFESSPA").PontoResolucao.Should().Be("HABILITACAO");
        dados.Single(static f => f.Codigo == "IDADE_NO_ENVIO_DA_HABILITACAO").PontoResolucao.Should().Be("HABILITACAO");
        dados.Single(static f => f.Codigo == "EMAIL_GOOGLE_BANCA").PontoResolucao.Should().Be("HABILITACAO");
    }

    [Fact(DisplayName = "Cardinalidade: categoria de renda do membro, condição de atendimento, edições do ENEM, modalidades, recurso de acessibilidade e tipo de deficiência são multivalorados; os demais escalares")]
    public async Task Seed_CardinalidadeCoerente()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        List<DadoCandidato> dados = await ctx.DadosCandidato.AsNoTracking().Where(static f => f.SemeadoPeloSistema).ToListAsync();

        string[] multivalorados = [.. dados
            .Where(f => f.Cardinalidade == QuantidadeDeValores.VariosValores)
            .Select(f => f.Codigo)
            .OrderBy(c => c, StringComparer.Ordinal)];

        multivalorados.Should().Equal("CATEGORIA_RENDA_MEMBRO_FAMILIA", "CONDICAO_ATENDIMENTO", "EDICOES_DO_ENEM", "MODALIDADE", "MODALIDADE_SEGUNDA_OPCAO", "RECURSO_ACESSIBILIDADE", "TIPO_DEFICIENCIA");
        dados.Where(f => f.Cardinalidade != QuantidadeDeValores.VariosValores)
            .Should().OnlyContain(f => f.Cardinalidade == QuantidadeDeValores.ValorUnico);
    }

    [Fact(DisplayName = "Seed de DadoValorDominio: os categóricos estáticos de sistema têm os valores filhos esperados")]
    public async Task Seed_DadoValorDominio_MaterializaOsValoresDosCategoricosEstaticos()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        // Só os valores dos dados de sistema: o catálogo também tem dados do administrador semeados.
        List<DadoValorDominio> valores = await ctx.DadosValorDominio.AsNoTracking()
            .Where(v => ctx.Set<DadoCandidato>().Any(f => f.Id == v.DadoCandidatoId && f.SemeadoPeloSistema))
            .ToListAsync();
        valores.Should().HaveCount(DadoValorDominioSeed.Itens.Count).And.HaveCount(156);

        await ConferirCorRacaAsync(ctx, valores);
        await ConferirSexoENacionalidadeAsync(ctx, valores);
        await ConferirValoresFamiliaresAsync(ctx, valores);
        await ConferirOrgaoEmissorAsync(ctx, valores);
        await ConferirValoresDeEscolaridadeAsync(ctx, valores);
        await ConferirAusenciaDeValoresDaModalidadeAsync(ctx, valores);
    }

    [Fact]
    public async Task Seed_AgregadoDeParentescos_HerdaNovosVinculos()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        DadoCandidato membro = await ctx.DadosCandidato.AsNoTracking().Include(d => d.ValoresDominioDeclarados)
            .SingleAsync(d => d.Codigo == "PARENTESCO_MEMBRO_FAMILIA");
        DadoCandidato agregado = CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("PARENTESCOS_NA_FAMILIA", "Vínculos familiares", "Vínculos da família."),
            membro.Codigo, new CatalogoDeDados([membro], []),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal,
                "Composição familiar.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        VocabularioDoCatalogo.ParaRegras([membro, agregado])["PARENTESCOS_NA_FAMILIA"].Valores
            .Select(v => v.Codigo).Should().Contain(["ENTEADO", "MENOR_SOB_GUARDA"]);
    }

    private static async Task ConferirCorRacaAsync(UniPlusDbContext ctx, List<DadoValorDominio> valores)
    {
        DadoCandidato corRaca = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "COR_RACA");
        string[] codigosCorRaca = [.. valores
            .Where(v => v.DadoCandidatoId == corRaca.Id)
            .OrderBy(v => v.Ordem)
            .Select(v => v.Codigo)];
        codigosCorRaca.Should().Equal("BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA", "NAO_INFORMADO");
        valores.Where(v => v.DadoCandidatoId == corRaca.Id).Should().OnlyContain(v =>
            v.Descricao != null && v.Ativo == (v.Codigo != "NAO_INFORMADO"));
    }

    private static async Task ConferirSexoENacionalidadeAsync(UniPlusDbContext ctx, List<DadoValorDominio> valores)
    {
        DadoCandidato sexo = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "SEXO");
        string[] codigosSexo = [.. valores
            .Where(v => v.DadoCandidatoId == sexo.Id)
            .OrderBy(v => v.Ordem)
            .Select(v => v.Codigo)];
        codigosSexo.Should().Equal("FEMININO", "MASCULINO", "INTERSEXO");

        DadoCandidato nacionalidade = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "NACIONALIDADE");
        string[] codigosNacionalidade = [.. valores
            .Where(v => v.DadoCandidatoId == nacionalidade.Id)
            .OrderBy(v => v.Ordem)
            .Select(v => v.Codigo)];
        codigosNacionalidade.Should().Equal("NATO", "NATURALIZADO", "ESTRANGEIRO");
    }

    private static async Task ConferirValoresFamiliaresAsync(UniPlusDbContext ctx, List<DadoValorDominio> valores)
    {
        DadoCandidato parentesco = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "PARENTESCO_MEMBRO_FAMILIA");
        ConferirParentescos(valores, parentesco);
        (await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "SOB_GUARDA_MEMBRO_FAMILIA")).Ativo.Should().BeFalse();

        DadoCandidato estadoCivil = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "ESTADO_CIVIL");
        valores.Where(v => v.DadoCandidatoId == estadoCivil.Id).OrderBy(v => v.Ordem).Select(v => v.Codigo)
            .Should().Equal("SOLTEIRO", "CASADO", "UNIAO_ESTAVEL", "SEPARADO", "DIVORCIADO", "VIUVO");

    }

    private static void ConferirParentescos(List<DadoValorDominio> valores, DadoCandidato parentesco)
    {
        string[] codigosParentesco = [.. valores
            .Where(v => v.DadoCandidatoId == parentesco.Id)
            .OrderBy(v => v.Ordem)
            .Select(v => v.Codigo)];
        codigosParentesco.Should().Equal(
            "PROPRIO_CANDIDATO", "CONJUGE_OU_COMPANHEIRO", "PAI_OU_MAE", "FILHO", "PADRASTO_OU_MADRASTA",
            "ENTEADO", "SOGRO", "GENRO_OU_NORA", "IRMAO", "AVO",
            "NETO", "CUNHADO", "BISNETO", "TIO", "SOBRINHO",
            "PRIMO", "OUTRO_PARENTE", "MENOR_SOB_GUARDA", "MENOR_SOB_TUTELA", "PESSOA_SOB_CURATELA",
            "RESPONSAVEL_LEGAL", "NAO_PARENTE", "FILHO_OU_ENTEADO");
        valores.Where(v => v.DadoCandidatoId == parentesco.Id && v.Codigo != "FILHO_OU_ENTEADO").Should().OnlyContain(v => v.Ativo);
        valores.Single(v => v.DadoCandidatoId == parentesco.Id && v.Codigo == "FILHO_OU_ENTEADO").Ativo.Should().BeFalse();
    }

    private static async Task ConferirOrgaoEmissorAsync(UniPlusDbContext ctx, List<DadoValorDominio> valores)
    {
        // O órgão emissor do RG: a lista fechada termina em "Outro", que pede o nome do órgão.
        DadoCandidato orgaoEmissor = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "RG_ORGAO_EMISSOR");
        valores.Where(v => v.DadoCandidatoId == orgaoEmissor.Id).OrderBy(v => v.Ordem).Select(v => v.Codigo)
            .Should().Equal("SSP", "PC", "DETRAN", "IFP", "PM", "CBM", "EB", "MB", "FAB", "DPF", "MRE", "OUTRO");
    }

    private static async Task ConferirValoresDeEscolaridadeAsync(UniPlusDbContext ctx, List<DadoValorDominio> valores)
    {
        DadoCandidato formaDeConclusao = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "FORMA_CONCLUSAO_EM");
        valores.Where(v => v.DadoCandidatoId == formaDeConclusao.Id).OrderBy(v => v.Ordem).Select(v => v.Codigo)
            .Should().Equal("REGULAR", "EJA", "ENCCEJA", "PROFICIENCIA", "ENEM");

        // A parte em escola privada com bolsa integral fica separada da parte fora da rede pública sem
        // ela, e "Concluí por certificação" é o último valor.
        DadoCandidato ondeCursou = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "ONDE_CURSOU_EM");
        valores.Where(v => v.DadoCandidatoId == ondeCursou.Id).OrderBy(v => v.Ordem).Select(v => v.Codigo)
            .Should().Equal(
                "SOMENTE_PUBLICA", "COMUNITARIA_CAMPO", "PRIVADA_BOLSA_INTEGRAL", "PRIVADA_BOLSA_PARCIAL", "PRIVADA",
                "PUBLICA_E_PRIVADA_BOLSA_INTEGRAL", "PUBLICA_E_FORA_DA_REDE", "PUBLICA_E_COMUNITARIA", "SISTEMA_S", "EXTERIOR",
                "MAIS_DE_UM_FORA_DA_REDE", "CERTIFICACAO");
    }

    private static async Task ConferirAusenciaDeValoresDaModalidadeAsync(UniPlusDbContext ctx, List<DadoValorDominio> valores)
    {
        DadoCandidato modalidade = await ctx.DadosCandidato.AsNoTracking().SingleAsync(f => f.Codigo == "MODALIDADE");
        valores.Should().NotContain(v => v.DadoCandidatoId == modalidade.Id,
            "MODALIDADE é escopo-processo — não tem DadoValorDominio filhos");
    }

    [Fact(DisplayName = "Seed bate com o roster literal independente da ADR-0111/ADR-0116 (autoridade), não só com a própria fonte")]
    public async Task Seed_BateComRosterIndependente()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        List<DadoCandidato> dados = await ctx.DadosCandidato.AsNoTracking().Where(static f => f.SemeadoPeloSistema).ToListAsync();

        dados.Should().HaveCount(DadosEsperados.Length);

        ConferirDadosEsperados(dados);
        ConferirDadosDaValidade(dados);

        // O egresso de escola pública chega ao banco com a regra padrão que deriva das duas perguntas.
        dados.Single(static f => f.Codigo == "EGRESSO_ESCOLA_PUBLICA").RegrasPadrao.SelectMany(static r => r.DadosCitados).Distinct()
            .Should().BeEquivalentTo(["FORMA_CONCLUSAO_EM", "ONDE_CURSOU_EM"]);
    }

    private static void ConferirDadosEsperados(List<DadoCandidato> dados)
    {
        // Os campos de membro da composição familiar; todos os demais são do candidato.
        HashSet<string> deMembroDeGrupo = ["MAIOR_IDADE_MEMBRO_FAMILIA", "SEM_RENDA_MEMBRO_FAMILIA", "SOB_GUARDA_MEMBRO_FAMILIA", "PARENTESCO_MEMBRO_FAMILIA",
            "CATEGORIA_RENDA_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA", "RENDA_BRUTA_MENSAL_MEMBRO_FAMILIA", "DECLARA_IRPF_MEMBRO_FAMILIA", "DESEMPREGADO_ULTIMOS_3_MESES_MEMBRO_FAMILIA", "NOME_MEMBRO_FAMILIA", "CPF_MEMBRO_FAMILIA", "IDADE_MEMBRO_FAMILIA"];

        foreach ((string Codigo, string IdSufixo, TipoDoDado Dominio, OrigemDado Origem, QuantidadeDeValores Cardinalidade, string Binding, string PontoResolucao) esperado in DadosEsperados)
        {
            ConferirDadoEsperado(dados, esperado, deMembroDeGrupo);
        }
    }

    internal static void ConferirDadosDaValidade(IEnumerable<DadoCandidato> dados)
    {
        DadoCandidato pergunta = dados.Single(static d => d.Codigo == "CIN_TEM_DATA_DE_VALIDADE");
        (pergunta.Dominio, pergunta.Origem).Should().Be((TipoDoDado.SimOuNao, OrigemDado.Declarado));
        DadoCandidato idade = dados.Single(static d => d.Codigo == "IDADE_NA_DATA_DO_ENVIO");
        (idade.Dominio, idade.Origem).Should().Be((TipoDoDado.Numerico, OrigemDado.Calculado));
    }

    private static void ConferirDadoEsperado(
        List<DadoCandidato> dados,
        (string Codigo, string IdSufixo, TipoDoDado Dominio, OrigemDado Origem, QuantidadeDeValores Cardinalidade, string Binding, string PontoResolucao) esperado,
        HashSet<string> deMembroDeGrupo)
    {
        (string codigo, string idSufixo, TipoDoDado dominio, OrigemDado origem, QuantidadeDeValores cardinalidade, string binding, string pontoResolucao) = esperado;
        DadoCandidato dado = dados.Single(f => f.Codigo == codigo);
        dado.Id.Should().Be(Guid.Parse($"fa700000-0000-7000-8000-{idSufixo.PadLeft(12, '0')}"));
        dado.Dominio.Should().Be(dominio);
        dado.Origem.Should().Be(origem);
        dado.Cardinalidade.Should().Be(cardinalidade);
        dado.PontoResolucao.Should().Be(pontoResolucao);
        dado.Binding.Should().Be(binding);
        dado.Escopo.Should().Be(deMembroDeGrupo.Contains(codigo) ? EscopoDado.MembroGrupo : EscopoDado.Candidato);
    }
}
