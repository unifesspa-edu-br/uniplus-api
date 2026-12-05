namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// O modelo nas duas formas de leitura: a da manutenção (<see cref="ModeloFormularioDto"/>) e a do leitor entre
/// módulos (<see cref="ModeloFormularioView"/>), que traz o conteúdo na forma de entrada da escrita.
/// </summary>
public static class ModeloFormularioMapping
{
    /// <summary>O modelo na forma de leitura da manutenção, que volta à escrita sem transformação.</summary>
    public static ModeloFormularioDto ToDto(this ModeloFormulario modelo, QuantidadesDosDadosCitados quantidades, ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        return new ModeloFormularioDto(
            modelo.Id,
            modelo.Codigo,
            new DeclaracaoDoModeloDto(modelo.ServeAFaseDeInscricao, modelo.Obrigatorio),
            modelo.Ativo,
            new DescritivoDoModeloDto(modelo.Nome, modelo.Descricao, modelo.TipoProcessoCodigo),
            conteudo.ToDto(quantidades));
    }

    /// <summary>O conteúdo do modelo na forma de leitura da manutenção.</summary>
    public static ConteudoDoModeloDto ToDto(this ConteudoDoModelo conteudo, QuantidadesDosDadosCitados quantidades)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return new ConteudoDoModeloDto(
            conteudo.Titulo,
            [.. conteudo.Paginas.Select(p => PaginaParaLeitura(p, quantidades))],
            [.. conteudo.Itens.Select(i => ItemParaLeitura(i, quantidades))],
            [.. conteudo.Termos.Select(t => TermoParaLeitura(t, quantidades))],
            conteudo.Pressupostos,
            [.. conteudo.Grupos.Select(g => GrupoParaLeitura(g, quantidades))],
            conteudo.Documentos.ParaLeitura(quantidades));
    }

    /// <summary>Os dados que as condições das regras do modelo citam, sem repetição.</summary>
    public static IEnumerable<string> DadosCitadosNasCondicoes(this ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return conteudo.CondicoesDasRegras().Select(static c => c.Dado).Distinct(StringComparer.Ordinal);
    }

    private static PaginaDoFormularioDto PaginaParaLeitura(PaginaDoModelo pagina, QuantidadesDosDadosCitados quantidades) => new(
        pagina.Codigo, pagina.Ordem, CodigoComRotulo<TipoPaginaFormulario>.De(pagina.Tipo), LeituraDeRegras.BlocoLido(pagina.Bloco),
        new ApresentacaoDaPaginaDto(pagina.Titulo, pagina.Descricao, pagina.Aviso), pagina.Exibicao is { } exibicao ? LeituraDeRegras.ToDto(exibicao, quantidades) : null);

    private static ItemDoModeloDto ItemParaLeitura(ItemDoModelo item, QuantidadesDosDadosCitados quantidades) => new(
        item.DadoCodigo, item.Ordem, item.PaginaCodigo, item.Apresentacao.ToDto(), item.Regras.ToDto(quantidades));

    private static TermoDoModeloDto TermoParaLeitura(TermoDoModelo termo, QuantidadesDosDadosCitados quantidades) => new(
        termo.Codigo, termo.Ordem, new VersaoDoTermoDoModeloDto(termo.TermoId, termo.VersaoId), termo.Regras.ToDto(quantidades));

    private static GrupoDoModeloDto GrupoParaLeitura(GrupoDoModelo grupo, QuantidadesDosDadosCitados quantidades) => new(
        grupo.Codigo, grupo.Ordem, grupo.PaginaCodigo, grupo.Rotulo, grupo.Ocorrencias.ToDto(), grupo.Regras.ToDto(quantidades),
        [.. grupo.Subitens.Select(i => ItemParaLeitura(i, quantidades))]);

    /// <summary>O modelo na forma do leitor entre módulos, com o conteúdo na forma de entrada da escrita.</summary>
    public static ModeloFormularioView ToView(this ModeloFormulario modelo)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        return new ModeloFormularioView(
            modelo.Id,
            modelo.Codigo,
            modelo.Nome,
            modelo.Descricao,
            modelo.Declaracao,
            modelo.TipoProcessoCodigo,
            modelo.Ativo,
            modelo.Conteudo.ParaEntrada());
    }

    /// <summary>O conteúdo do modelo na forma de entrada da escrita.</summary>
    public static ConteudoDoModeloInput ParaEntrada(this ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return new ConteudoDoModeloInput(
            [.. conteudo.Paginas.Select(PaginaParaEntrada)],
            [.. conteudo.Itens.Select(ItemParaEntrada)],
            [.. conteudo.Termos.Select(TermoParaEntrada)],
            conteudo.Pressupostos,
            [.. conteudo.Grupos.Select(GrupoParaEntrada)],
            conteudo.Titulo,
            conteudo.Documentos.ParaEntrada());
    }

    private static PaginaDoFormularioInput PaginaParaEntrada(PaginaDoModelo pagina) => new(
        pagina.Codigo, pagina.Ordem, pagina.Tipo.Codigo(),
        new ApresentacaoDaPaginaInput(pagina.Titulo, pagina.Descricao, pagina.Aviso), pagina.Bloco?.Codigo(), EntradaDeRegras.ParaEntrada(pagina.Exibicao));

    private static DadoColetadoInput ItemParaEntrada(ItemDoModelo campo) => new(
        campo.DadoCodigo, campo.Ordem, EntradaDeRegras.ParaEntrada(campo.Apresentacao), EntradaDeRegras.ParaEntrada(campo.Regras), campo.PaginaCodigo);

    private static TermoExigidoInput TermoParaEntrada(TermoDoModelo termo) => new(
        termo.Codigo, termo.Ordem, new VersaoDoTermoInput(termo.TermoId, termo.VersaoId), EntradaDeRegras.ParaEntrada(termo.Regras));

    private static GrupoColetadoInput GrupoParaEntrada(GrupoDoModelo grupo) => new(
        grupo.Codigo, grupo.Ordem, grupo.Rotulo, EntradaDeRegras.ParaEntrada(grupo.Ocorrencias), EntradaDeRegras.ParaEntrada(grupo.Regras),
        [.. grupo.Subitens.Select(ItemParaEntrada)], grupo.PaginaCodigo);
}
