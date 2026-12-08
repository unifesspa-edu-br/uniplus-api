namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

internal static class ProtecaoDoCatalogoMapping
{
    public const string TipoDocumento = CadastrosDaProtecaoDoCatalogo.TipoDocumento;
    public const string Dado = CadastrosDaProtecaoDoCatalogo.Dado;

    public static AprovacaoDaProtecaoDto ToDto(this AprovacaoDaProtecao aprovacao)
    {
        ArgumentNullException.ThrowIfNull(aprovacao);
        return new AprovacaoDaProtecaoDto(
            CodigoComRotulo<SituacaoDaAprovacao>.De(aprovacao.Situacao),
            aprovacao.Ciclo.Numero,
            aprovacao.SolicitadaEm,
            aprovacao.DecididaEm,
            ClassificacaoRecomendada(aprovacao.ClassificacaoRecomendada),
            aprovacao.Justificativa,
            aprovacao.AceitaEm,
            aprovacao.ManifestadaEm,
            aprovacao.ManifestacaoDesfavoravelVigente,
            aprovacao.ManifestacoesNoCiclo);
    }

    public static ItemDaProtecaoDoCatalogoDto ToItemDaProtecao(this TipoDocumento tipo)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        return new ItemDaProtecaoDoCatalogoDto(
            TipoDocumento,
            tipo.Id,
            tipo.Codigo.Valor,
            tipo.Nome,
            CodigoComRotulo<ClassificacaoDeProtecao>.De(tipo.ClassificacaoProtecao),
            tipo.FinalidadeTratamento,
            CodigoComRotulo<HipoteseLegalTratamento>.De(tipo.HipoteseLegal),
            tipo.Aprovacao.ToDto());
    }

    public static ItemDaProtecaoDoCatalogoDto ToItemDaProtecao(this DadoCandidato dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return new ItemDaProtecaoDoCatalogoDto(
            Dado,
            dado.Id,
            dado.Codigo,
            dado.Nome,
            CodigoComRotulo<ClassificacaoDeProtecao>.De(dado.ClassificacaoProtecao),
            dado.FinalidadeTratamento,
            CodigoComRotulo<HipoteseLegalTratamento>.De(dado.HipoteseLegal),
            dado.Aprovacao.ToDto());
    }

    /// <summary>O detalhe do tipo de documento, com os atos registrados e as manifestações vigentes do ciclo corrente.</summary>
    public static DetalheDaProtecaoDoCatalogoDto ToDetalheDaProtecao(
        this TipoDocumento tipo, IReadOnlyList<AtoDaProtecaoDoCatalogo> atos, ManifestacoesDoCiclo manifestacoes)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        ArgumentNullException.ThrowIfNull(atos);
        ArgumentNullException.ThrowIfNull(manifestacoes);

        // Agrupados por assunto: o item, a proteção, o circuito e o que o tipo pede ao candidato.
        return new DetalheDaProtecaoDoCatalogoDto(
            TipoDocumento, tipo.Id, tipo.Codigo.Valor, tipo.Nome, tipo.Descricao,
            CodigoComRotulo<ClassificacaoDeProtecao>.De(tipo.ClassificacaoProtecao), CodigoComRotulo<HipoteseLegalTratamento>.De(tipo.HipoteseLegal), tipo.FinalidadeTratamento,
            tipo.Aprovacao.ToDto(),
            Dado: null,
            new DetalheDoTipoDeDocumentoDto(tipo.Categoria, [.. tipo.FormatosAceitos.Select(static formato => formato.Codigo())], tipo.TamanhoMaximoBytes, MensagensDaVerificacaoDoArquivo.TamanhoFormatado(tipo.TamanhoMaximoBytes)),
            [.. atos.Select(static a => a.ToDto())],
            manifestacoes.ToVigentesDto());
    }

    /// <summary>O detalhe do dado, com os atos registrados e as manifestações vigentes do ciclo corrente.</summary>
    public static DetalheDaProtecaoDoCatalogoDto ToDetalheDaProtecao(
        this DadoCandidato dado, IReadOnlyList<AtoDaProtecaoDoCatalogo> atos, ManifestacoesDoCiclo manifestacoes)
    {
        ArgumentNullException.ThrowIfNull(dado);
        ArgumentNullException.ThrowIfNull(atos);
        ArgumentNullException.ThrowIfNull(manifestacoes);

        // Agrupados por assunto: o item, a proteção, o circuito e o que é o dado.
        return new DetalheDaProtecaoDoCatalogoDto(
            Dado, dado.Id, dado.Codigo, dado.Nome, dado.Descricao,
            CodigoComRotulo<ClassificacaoDeProtecao>.De(dado.ClassificacaoProtecao), CodigoComRotulo<HipoteseLegalTratamento>.De(dado.HipoteseLegal), dado.FinalidadeTratamento,
            dado.Aprovacao.ToDto(),
            dado.ToDetalheDoDado(),
            TipoDocumento: null,
            [.. atos.Select(static a => a.ToDto())],
            manifestacoes.ToVigentesDto());
    }

    public static AtoDaProtecaoDto ToDto(this AtoDaProtecaoDoCatalogo ato)
    {
        ArgumentNullException.ThrowIfNull(ato);

        // Agrupados por assunto: o ato, a proteção que ele retratou e os fundamentos da decisão.
        return new AtoDaProtecaoDto(
            AtosDaProtecao.ParaTokenCanonico(ato.Ato), ato.Instante, ato.AtorNome, ato.Ciclo.Numero,
            CodigoComRotulo<ClassificacaoDeProtecao>.De(ato.ClassificacaoProtecao), CodigoComRotulo<HipoteseLegalTratamento>.De(ato.HipoteseLegal), ato.FinalidadeTratamento,
            ClassificacaoRecomendada(ato.ClassificacaoRecomendada), ato.Justificativa, ato.DianteDeManifestacaoDesfavoravel);
    }

    public static DecisaoDaProtecaoDto ToDecisaoDto(this AtoDaProtecaoDoCatalogo ato)
    {
        ArgumentNullException.ThrowIfNull(ato);
        AtoDaProtecaoDto dto = ato.ToDto();

        // Agrupados por assunto: o item no instante da decisão, o ato, a proteção e os fundamentos.
        return new DecisaoDaProtecaoDto(
            CadastrosDoCatalogo.ParaTokenCanonico(ato.Cadastro), ato.ItemId, ato.ItemCodigo, ato.ItemNome,
            dto.Ato, dto.Instante, dto.AtorNome, dto.Ciclo,
            dto.ClassificacaoProtecao, dto.HipoteseLegal, dto.FinalidadeTratamento,
            dto.ClassificacaoRecomendada, dto.Justificativa, dto.DianteDeManifestacaoDesfavoravel);
    }

    private static DetalheDoDadoDto ToDetalheDoDado(this DadoCandidato dado) =>
        new(
            CodigoComRotulo<TipoDoDado>.De(dado.Dominio),
            CodigoComRotulo<QuantidadeDeValores>.De(dado.Cardinalidade),
            dado.SemeadoPeloSistema,
            dado.ComponenteExibicao is { } componente ? CodigoComRotulo<ComponenteDeExibicao>.De(componente) : null,
            [.. dado.ValoresDominioDeclarados
                .Where(static v => v.Ativo)
                .OrderBy(static v => v.Ordem)
                .ThenBy(static v => v.Codigo, StringComparer.Ordinal)
                .Select(static v => new DetalheDoValorDoDadoDto(v.Codigo, v.Descricao, v.Orientacao))]);

    private static CodigoComRotulo<ClassificacaoDeProtecao>? ClassificacaoRecomendada(ClassificacaoDeProtecao? classificacao) =>
        classificacao is { } valor ? CodigoComRotulo<ClassificacaoDeProtecao>.De(valor) : null;
}
