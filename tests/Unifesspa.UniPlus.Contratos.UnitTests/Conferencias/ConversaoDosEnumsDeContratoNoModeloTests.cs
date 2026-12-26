namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Contratos.UnitTests.TestSupport;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Portal.Infrastructure.Persistence;

/// <summary>
/// Regras de arquitetura da conversão dos enums de contrato (ADR-0176): em todo <see cref="Microsoft.EntityFrameworkCore.DbContext"/>
/// da solução, toda propriedade escalar, de tipo próprio ou de tipo complexo, e todo elemento de coleção primitiva cujo tipo
/// é enum com código de contrato grava pelo conversor do código, e cada coleção primitiva de enum com código usa o conversor do elemento. A leitura é do modelo finalizado, o que o EF aplica, e não do texto da configuração. Como nenhum modelo da
/// solução guarda enum com código hoje, a mesma regra roda sobre modelos sintéticos, com e sem a convenção, para que a
/// conferência não aprove por conjunto vazio.
/// </summary>
public sealed class ConversaoDosEnumsDeContratoNoModeloTests
{
    private static readonly string[] PropriedadesComEnumDeContrato =
        ["Modalidade", "Alternativa", "Uso", "Formato", "Impressao", "Preferidas"];

    private static readonly string[] ColunasDeRecusaSemOriginal =
    [
        "ArquivoDoModeloDeDocumento.MotivoDaRecusa",
        "ArquivoDaApresentacao.MotivoDaRecusa",
        "DocumentoAPublicar.MotivoDaRecusa",
        "TermoAssinadoDaBanca.MotivoDaRecusa",
    ];

    private static readonly string[] CodigosDeRecusaSemOriginal =
    [
        "TAMANHO_EXCEDIDO", "FORMATO_NAO_CORRESPONDE", "PDF_COM_SENHA", "NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA",
    ];

    [Fact(DisplayName = "O percurso encontra propriedades no modelo do monólito")]
    public void PercursoEncontraPropriedadesNoModeloDoMonolito()
    {
        using MonolitoDbContext contexto = new MonolitoDbContextDesignTimeFactory().CreateDbContext([]);
        IModel monolito = contexto.GetService<IDesignTimeModel>().Model;

        PontosDoModelo.Em(monolito).Should().NotBeEmpty("um percurso vazio aprovaria a regra sem olhar o modelo");
    }

    [Fact(DisplayName = "Todo enum com código de contrato dos `DbContext` da solução grava pelo conversor do código")]
    public void TodoEnumComCodigoDosModelosDaSolucaoGravaPeloConversorDoCodigo()
    {
        using MonolitoDbContext monolito = new MonolitoDbContextDesignTimeFactory().CreateDbContext([]);
        using PortalDbContext portal = new PortalDbContextDesignTimeFactory().CreateDbContext([]);
        string[] violacoes =
        [
            .. PontosDoModelo.QueNaoGravamPeloCodigo(monolito.GetService<IDesignTimeModel>().Model).Select(ponto => $"MonolitoDbContext: {ponto.Descricao}"),
            .. PontosDoModelo.QueNaoGravamPeloCodigo(portal.GetService<IDesignTimeModel>().Model).Select(ponto => $"PortalDbContext: {ponto.Descricao}"),
        ];

        violacoes.Should().BeEmpty(
            "o código de contrato é a única representação gravada do enum: sem o conversor do código o banco guardaria o número ou o nome. Violações:\n"
            + string.Join("\n", violacoes));
    }

    [Fact(DisplayName = "Os comentários das colunas de enum listam os códigos aceitos")]
    public void Modelos_EnumsComCodigo_ComentamAColunaComAListaDeclarada()
    {
        using MonolitoDbContext monolito = new MonolitoDbContextDesignTimeFactory().CreateDbContext([]);
        using PortalDbContext portal = new PortalDbContextDesignTimeFactory().CreateDbContext([]);
        PontoDoModelo[] pontos = [.. PontosDoModelo.Em(monolito.GetService<IDesignTimeModel>().Model),
            .. PontosDoModelo.Em(portal.GetService<IDesignTimeModel>().Model)];
        ConferirComentarios(pontos);
    }

    private static void ConferirComentarios(PontoDoModelo[] pontos)
    {
        foreach (string coluna in ColunasDeRecusaSemOriginal)
        {
            pontos.Where(p => p.GuardaEnumDeContrato && p.Descricao == coluna).Should().ContainSingle(coluna);
        }

        foreach (PontoDoModelo ponto in pontos.Where(p => p.GuardaEnumDeContrato))
        {
            if (ColunasDeRecusaSemOriginal.Contains(ponto.Descricao, StringComparer.Ordinal))
                ConferirComentarioDeRecusaSemOriginal(ponto);
            else
                ConferirComentario(ponto);
        }
    }

    private static void ConferirComentario(PontoDoModelo ponto)
    {
        string[] codigos = EnumsDeContrato.Declarados(ponto.TipoDoValor).Select(d => d.Codigo).ToArray();
        ponto.Comentario.Should().NotBeNull(ponto.Descricao);
        string comentario = ponto.Comentario!;
        string prefixo = codigos.Length == 1 ? "Código: " : "Códigos: ";
        int inicio = comentario.IndexOf(prefixo, StringComparison.Ordinal);
        inicio.Should().BeGreaterThanOrEqualTo(0, ponto.Descricao);
        comentario.Should().EndWith(".", ponto.Descricao);
        string descricao = comentario[..inicio];
        descricao.Should().NotContain("Código:").And.NotContain("Códigos:");
        ConferirOrdemDosCodigos(comentario, codigos, inicio + prefixo.Length);
    }

    private static void ConferirComentarioDeRecusaSemOriginal(PontoDoModelo ponto)
    {
        ponto.Comentario.Should().NotBeNull(ponto.Descricao);
        string comentario = ponto.Comentario!;
        string lista = $"Códigos: {string.Join(", ", CodigosDeRecusaSemOriginal)}.";
        comentario.Should().EndWith(lista, ponto.Descricao);
        string descricao = comentario[..^lista.Length];
        descricao.Should().NotContain("Código:").And.NotContain("Códigos:");
        foreach (string codigo in EnumsDeContrato.Declarados(ponto.TipoDoValor).Select(d => d.Codigo))
        {
            descricao.Should().NotContain(codigo, ponto.Descricao);
            if (!CodigosDeRecusaSemOriginal.Contains(codigo, StringComparer.Ordinal))
                comentario.Should().NotContain(codigo, ponto.Descricao);
        }
    }

    private static void ConferirOrdemDosCodigos(string comentario, string[] codigos, int inicio)
    {
        foreach (string codigo in codigos)
        {
            int posicao = comentario.IndexOf(codigo, inicio, StringComparison.Ordinal);
            posicao.Should().BeGreaterThanOrEqualTo(inicio, codigo);
            inicio = posicao + codigo.Length;
        }
    }

    [Fact(DisplayName = "O percurso encontra o enum com código em escalar, opcional, tipo próprio, tipo complexo aninhado e coleção primitiva")]
    public void PercursoEncontraOEnumComCodigoEmTodosOsLugaresDoModeloSintetico()
    {
        IReadOnlyList<PontoDoModelo> pontos = PontosDoModelo.Em(ModeloSinteticoComEnumsDeContrato.ModeloComAConvencao());

        IEnumerable<PontoDoModelo> comEnumDeContrato = pontos.Where(ponto => ponto.GuardaEnumDeContrato);

        comEnumDeContrato.Should().HaveCount(6);
        comEnumDeContrato.Select(ponto => ponto.Propriedade).Should().BeEquivalentTo(PropriedadesComEnumDeContrato);
    }

    [Fact(DisplayName = "Com a convenção aplicada, todos os pontos de enum com código do modelo sintético usam o conversor do código")]
    public void ModeloSinteticoComAConvencao_NaoTemViolacao()
    {
        IModel modelo = ModeloSinteticoComEnumsDeContrato.ModeloComAConvencao();

        PontosDoModelo.QueNaoGravamPeloCodigo(modelo).Should().BeEmpty();
        PontosDoModelo.Em(modelo).Where(ponto => ponto.GuardaEnumDeContrato)
            .Should().OnlyContain(ponto => ponto.UsaOConversorDoCodigo);
    }

    [Fact(DisplayName = "Sem a convenção, a regra acusa todos os pontos de enum com código do modelo sintético")]
    public void ModeloSinteticoSemAConvencao_AcusaTodosOsPontos()
    {
        IReadOnlyList<PontoDoModelo> violacoes = PontosDoModelo.QueNaoGravamPeloCodigo(ModeloSinteticoComEnumsDeContrato.ModeloSemAConvencao());

        violacoes.Should().HaveCount(6);
        violacoes.Select(ponto => ponto.Propriedade).Should().BeEquivalentTo(PropriedadesComEnumDeContrato);
    }

}
