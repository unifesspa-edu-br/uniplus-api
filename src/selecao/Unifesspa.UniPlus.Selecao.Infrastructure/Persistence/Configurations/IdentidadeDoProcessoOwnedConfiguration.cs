namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Forma das colunas da identidade do processo na tabela <c>processos_seletivos</c>: o nome, o identificador legível, a origem dos
/// candidatos e as cópias do tipo e da unidade administradora. Os nomes das colunas são os de sempre: a identidade é um valor da
/// raiz, e não uma tabela à parte.
/// </summary>
internal static class IdentidadeDoProcessoOwnedConfiguration
{
    internal const string NomeDoIndiceDoIdentificadorLegivel = "ux_processos_seletivos_identificador_legivel";

    // Falha ao ler um valor inválido do banco para preservar a integridade do identificador legível.
    private static readonly ValueConverter<IdentificadorLegivel, string> IdentificadorLegivelConverter =
        new(
            identificador => identificador.Valor,
            valor => ObjetoDeValorGravado.Reidratar(IdentificadorLegivel.Criar(valor), nameof(IdentificadorLegivel)));

    internal static void ConfigurarIdentidade(this OwnedNavigationBuilder<ProcessoSeletivo, IdentidadeDoProcessoDeclarada> identidade)
    {
        ArgumentNullException.ThrowIfNull(identidade);

        identidade.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarColunasProprias(identidade);
        identidade.OwnsOne(x => x.TipoProcesso, ConfigurarTipoDoProcesso);
        identidade.Navigation(x => x.TipoProcesso).IsRequired();
        identidade.OwnsOne(x => x.UnidadeAdministradora, ConfigurarUnidadeAdministradora);
        identidade.Navigation(x => x.UnidadeAdministradora).IsRequired();
    }

    // Todo processo gravado tem identificador legível, escolhido no cadastro. O índice único não filtra os excluídos
    // logicamente: o endereço público de um certame excluído não pode ser herdado por outro.
    private static void ConfigurarColunasProprias(OwnedNavigationBuilder<ProcessoSeletivo, IdentidadeDoProcessoDeclarada> identidade)
    {
        identidade.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(ProcessoSeletivoConfiguration.NomeMaxLength).IsRequired()
            .HasComment("Nome do processo seletivo informado no cadastro.");
        identidade.Property(x => x.IdentificadorLegivel).HasColumnName("identificador_legivel")
            .HasConversion(IdentificadorLegivelConverter).HasMaxLength(FormatoKebab.ComprimentoMaximo).IsRequired()
            .HasComment("Identificador legível escolhido no cadastro; dele derivam o endereço público do certame e a chave no acervo.");
        identidade.Property(x => x.OrigemCandidatos).HasColumnName("origem_candidatos").HasMaxLength(TamanhoDoCodigoDeContrato.Maximo).IsRequired()
            .HasComment("Como os candidatos chegam ao processo.");
        identidade.Property(x => x.TipoDeAtoDeReferenciaDaAnalise).HasColumnName("tipo_ato_referencia_analise").HasMaxLength(128)
            .HasComment("Tipo de ato de referência das análises das chamadas.");
        identidade.HasIndex(x => x.IdentificadorLegivel).IsUnique().HasDatabaseName(NomeDoIndiceDoIdentificadorLegivel);
    }

    private static void ConfigurarTipoDoProcesso(OwnedNavigationBuilder<IdentidadeDoProcessoDeclarada, TipoProcessoSnapshot> tipo)
    {
        tipo.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        tipo.Property(x => x.OrigemId)
            .HasColumnName("tipo_processo_origem_id")
            .IsRequired()
            .HasComment("Identificador do tipo de processo no cadastro de origem, copiado na criação.");
        tipo.Property(x => x.Codigo).HasColumnName("tipo_processo_codigo").HasMaxLength(FormatoDoCodigo.ComprimentoMaximo).IsRequired().HasComment("Código do tipo de processo copiado do cadastro na criação.");
        tipo.Property(x => x.Nome).HasColumnName("tipo_processo_nome").HasMaxLength(200).IsRequired().HasComment("Nome do tipo de processo copiado do cadastro na criação.");
    }

    private static void ConfigurarUnidadeAdministradora(OwnedNavigationBuilder<IdentidadeDoProcessoDeclarada, UnidadeAdministradoraSnapshot> unidade)
    {
        unidade.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarDadosDaUnidade(unidade);
        ConfigurarCidadeDaUnidade(unidade);
    }

    private static void ConfigurarDadosDaUnidade(OwnedNavigationBuilder<IdentidadeDoProcessoDeclarada, UnidadeAdministradoraSnapshot> u)
    {
        u.Property(x => x.Sigla).HasColumnName("unidade_administradora_sigla").HasMaxLength(50).IsRequired()
            .HasComment("Cópia da sigla da Unidade administradora no momento da criação — não reflete edições posteriores no cadastro de origem.");
        u.Property(x => x.Codigo).HasColumnName("unidade_administradora_codigo").HasMaxLength(50).IsRequired()
            .HasComment("Cópia do código da Unidade administradora no momento da criação — não reflete edições posteriores no cadastro de origem.");
        u.Property(x => x.IdentificadorNoEnderecoWeb).HasColumnName("unidade_administradora_identificador_no_endereco_web").HasMaxLength(64).IsRequired()
            .HasComment("Cópia do identificador no endereço web da Unidade administradora no momento da criação — não reflete edições posteriores no cadastro de origem.");
        u.Property(x => x.Nome).HasColumnName("unidade_administradora_nome").HasMaxLength(UnidadeAdministradoraSnapshot.NomeMaxLength).IsRequired()
            .HasComment("Cópia do nome da Unidade administradora no momento da criação — não reflete edições posteriores no cadastro de origem.");
        u.Property(x => x.Tipo).HasColumnName("unidade_administradora_tipo").HasMaxLength(30).IsRequired()
            .HasComment("Código do tipo da unidade administradora copiado na criação: REITORIA, PRO_REITORIA, CENTRO, INSTITUTO, FACULDADE, DEPARTAMENTO, COORDENACAO, DIRETORIA, DIVISAO, NUCLEO ou OUTRO.");
    }

    // Cidade da unidade administradora: cópia opcional, tudo ou nada. É obrigatória para processo novo, conforme
    // CriarProcessoSeletivoCommandHandler.
    private static void ConfigurarCidadeDaUnidade(OwnedNavigationBuilder<IdentidadeDoProcessoDeclarada, UnidadeAdministradoraSnapshot> u)
    {
        u.Property(x => x.CidadeCodigoIbge)
            .HasColumnName("unidade_administradora_cidade_codigo_ibge")
            .HasMaxLength(ReferenciaCidadeGeo.CodigoIbgeLength)
            .IsFixedLength()
            .HasComment("Cópia do código IBGE da cidade da Unidade administradora no momento da criação, quando a unidade a informa.");
        u.Property(x => x.CidadeNome)
            .HasColumnName("unidade_administradora_cidade_nome")
            .HasMaxLength(ReferenciaCidadeGeo.NomeMaxLength)
            .HasComment("Cópia do nome de exibição da cidade da Unidade administradora no momento da criação.");
        u.Property(x => x.CidadeUf)
            .HasColumnName("unidade_administradora_cidade_uf")
            .HasMaxLength(ReferenciaCidadeGeo.UfLength)
            .IsFixedLength()
            .HasComment("Cópia da UF da cidade da Unidade administradora no momento da criação.");
    }
}
