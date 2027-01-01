namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal enum FormaDoIdentificador
{
    Mascarado,
    Completo,
    DetalheAdministrativo,

    /// <summary>Por extenso, menos o CPF, que aparece como em <see cref="CpfNoCadastro"/>.</summary>
    CadastroDaBanca,
}

/// <summary>
/// O resolvedor da inscrição: para cada resposta, a proteção que o processo congelou (classificação e base legal), o
/// rótulo, a descrição, o tipo e o componente, e o valor na forma do tipo (ADR-0153). É o único lugar que responde "qual é
/// a proteção deste item" para a consulta administrativa; a permissão que decide a saída é do projetor.
/// </summary>
/// <remarks>
/// O identificador mantém a classificação própria e sua forma depende da leitura solicitada.
/// O valor sai pelo par do identificador. Para identificadores, a resposta ausente ou vazia não gera item; nos demais
/// dados, o item sai com o valor respondido na forma do tipo. A classificação que não se resolve vale como sensível.
/// </remarks>
internal static class ItensDaInscricao
{
    /// <summary>A máscara total dos identificadores que não são o CPF, até a proteção de dados definir a própria.</summary>
    public const string MascaraTotal = "•••••••";

    /// <summary>As respostas do formulário agrupadas por seção, na ordem de coleta, com todos os itens, sem decidir a saída.</summary>
    public static IReadOnlyList<SecaoDaInscricaoDto> Secoes(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> gruposRespondidos,
        DadosDaVersao dados,
        bool podeRevelar,
        FormaDoIdentificador formaDoIdentificador,
        IPermissoesDaProjecao? decisoes = null)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(gruposRespondidos);
        ArgumentNullException.ThrowIfNull(dados);

        return AgruparPorSecao(
            ItensDeFora(respostas, dados, podeRevelar, formaDoIdentificador), GruposRespondidos(gruposRespondidos, dados, podeRevelar, formaDoIdentificador, decisoes), dados.TitulosDasSecoes);
    }

    private sealed record ItemNaSecao(int? Ordem, string Secao, ItemDeRespostaDto Item);

    private sealed record GrupoNaSecao(int Ordem, string Secao, GrupoDaInscricaoDto Grupo);

    private static List<ItemNaSecao> ItensDeFora(IReadOnlyDictionary<string, JsonElement> respostas, DadosDaVersao dados, bool podeRevelar, FormaDoIdentificador formaDoIdentificador)
    {
        List<ItemNaSecao> itens = [];
        foreach ((string codigo, JsonElement valor) in respostas)
        {
            if (OmitirNomeSocial(codigo, respostas, formaDoIdentificador))
            {
                continue;
            }

            if (dados.Coletados.TryGetValue(codigo, out DadoDoProcesso? dado) && ItemDeFora(dado, valor, podeRevelar, formaDoIdentificador) is { } item)
            {
                itens.Add(new ItemNaSecao(dado.Ordem, dado.Secao ?? string.Empty, item));
            }
        }

        return itens;
    }

    private static bool OmitirNomeSocial(string codigo, IReadOnlyDictionary<string, JsonElement> respostas, FormaDoIdentificador forma) =>
        forma == FormaDoIdentificador.DetalheAdministrativo && codigo == ConjuntoBasicoDaInscricao.NomeSocial
        && !PreferenciaDoNome.DesejaNomeSocial(respostas);

    private static ItemDeRespostaDto? ItemDeFora(DadoDoProcesso dado, JsonElement valor, bool podeRevelar, FormaDoIdentificador forma)
    {
        bool nomeCompleto = forma == FormaDoIdentificador.DetalheAdministrativo
            && PreferenciaDoNome.CodigosDosNomes.Contains(dado.Codigo);
        return Item(dado, valor, podeRevelar && !nomeCompleto, nomeCompleto ? FormaDoIdentificador.Completo : forma);
    }

    private static List<GrupoNaSecao> GruposRespondidos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> respondidos, DadosDaVersao dados, bool podeRevelar, FormaDoIdentificador formaDoIdentificador, IPermissoesDaProjecao? decisoes) =>
    [
        .. dados.Grupos.Where(g => respondidos.ContainsKey(g.Codigo))
            .Select(g => GrupoRespondido(g, respondidos[g.Codigo], dados, podeRevelar, formaDoIdentificador, decisoes)),
    ];

    private static GrupoNaSecao GrupoRespondido(GrupoDoProcesso grupo, IReadOnlyList<OcorrenciaDeGrupoInscricao> pessoas,
        DadosDaVersao dados, bool podeRevelar, FormaDoIdentificador formaDoIdentificador, IPermissoesDaProjecao? decisoes)
    {
        bool candidataUnica = pessoas.Count(p => CandidatoComoMembro.EhDoCandidato(p.Respostas)) == 1;
        OcorrenciaDaInscricaoDto[] ocorrencias = [.. pessoas.Select(p => Ocorrencia(grupo, p, candidataUnica, dados, podeRevelar, formaDoIdentificador, decisoes))];
        return new GrupoNaSecao(grupo.Ordem, grupo.Secao ?? string.Empty, new GrupoDaInscricaoDto(grupo.Codigo, grupo.Rotulo, ocorrencias, grupo.Ordem));
    }

    private static OcorrenciaDaInscricaoDto Ocorrencia(GrupoDoProcesso grupo, OcorrenciaDeGrupoInscricao ocorrencia,
        bool candidataUnica, DadosDaVersao dados, bool podeRevelar, FormaDoIdentificador formaDoIdentificador, IPermissoesDaProjecao? decisoes) =>
        new(
            ocorrencia.Id,
            [.. ocorrencia.Respostas
                .Where(r => grupo.Subitens.ContainsKey(r.Key))
                .OrderBy(r => grupo.Subitens[r.Key].Ordem)
                .Select(r => Item(grupo.Subitens[r.Key], r.Value, podeRevelar, formaDoIdentificador == FormaDoIdentificador.DetalheAdministrativo ? FormaDoIdentificador.Mascarado : formaDoIdentificador))
                .OfType<ItemDeRespostaDto>(),
             .. Derivados(ocorrencia.Calculadas
                .Where(p => decisoes is null || ProtecaoDaIdadeNaFamilia.Permite(p.Key, grupo, ocorrencia, candidataUnica, dados, decisoes))
                .ToDictionary(static p => p.Key, static p => p.Value.Resposta, StringComparer.Ordinal), dados)]);

    private static List<SecaoDaInscricaoDto> AgruparPorSecao(
        List<ItemNaSecao> itens, List<GrupoNaSecao> grupos, IReadOnlyDictionary<string, string> titulos) =>
    [
        .. itens.Select(static i => i.Secao).Concat(grupos.Select(static g => g.Secao)).Distinct(StringComparer.Ordinal)
            .Select(secao => (Ordem: PrimeiraOrdem(secao, itens, grupos), Dto: Secao(secao, itens, grupos, titulos)))
            .OrderBy(static s => s.Ordem)
            .Select(static s => s.Dto),
    ];

    private static int? PrimeiraOrdem(string secao, List<ItemNaSecao> itens, List<GrupoNaSecao> grupos) =>
        itens.Where(i => i.Secao == secao).Select(static i => i.Ordem)
            .Concat(grupos.Where(g => g.Secao == secao).Select(static g => (int?)g.Ordem)).Min();

    private static SecaoDaInscricaoDto Secao(
        string secao, List<ItemNaSecao> itens, List<GrupoNaSecao> grupos, IReadOnlyDictionary<string, string> titulos) =>
        new(
            secao,
            titulos.GetValueOrDefault(secao),
            [.. itens.Where(i => i.Secao == secao).OrderBy(static i => i.Ordem).Select(static i => i.Item)],
            [.. grupos.Where(g => g.Secao == secao).OrderBy(static g => g.Ordem).Select(static g => g.Grupo)]);

    /// <summary>O que o sistema calculou, com a proteção e a apresentação que a publicação congelou do dado derivado.</summary>
    public static IReadOnlyList<ItemDeRespostaDto> Derivados(IReadOnlyDictionary<string, JsonElement> derivados, DadosDaVersao dados)
    {
        ArgumentNullException.ThrowIfNull(derivados);
        ArgumentNullException.ThrowIfNull(dados);

        return
        [
            .. derivados
                .Where(d => dados.Derivados.ContainsKey(d.Key))
                .OrderBy(static d => d.Key, StringComparer.Ordinal)
                .Select(d => Item(dados.Derivados[d.Key], d.Value, podeRevelar: false, FormaDoIdentificador.Mascarado))
                .OfType<ItemDeRespostaDto>(),
        ];
    }

    /// <summary>
    /// Deixa só os itens que a decisão deixa aparecer, sem indício dos omitidos: a seção, o grupo e a ocorrência que ficam
    /// sem item algum também saem.
    /// </summary>
    public static IReadOnlyList<SecaoDaInscricaoDto> Permitidas(IReadOnlyList<SecaoDaInscricaoDto> secoes, IPermissoesDaProjecao decisoes)
    {
        ArgumentNullException.ThrowIfNull(secoes);
        ArgumentNullException.ThrowIfNull(decisoes);

        return
        [
            .. secoes
                .Select(s => new SecaoDaInscricaoDto(
                    s.Codigo,
                    s.Titulo,
                    Visiveis(s.Itens, decisoes),
                    GruposVisiveis(s.Grupos, decisoes)))
                .Where(static s => s.Itens.Count > 0 || s.Grupos.Count > 0),
        ];
    }

    private static IReadOnlyList<GrupoDaInscricaoDto> GruposVisiveis(IEnumerable<GrupoDaInscricaoDto> grupos, IPermissoesDaProjecao decisoes) =>
    [
        .. grupos.Select(g => new GrupoDaInscricaoDto(
            g.Codigo, g.Rotulo,
            [.. g.Ocorrencias
                .Select(o => new OcorrenciaDaInscricaoDto(o.Id, Visiveis(o.Itens, decisoes)))
                .Where(static o => o.Itens.Count > 0)],
            g.Ordem))
            .Where(static g => g.Ocorrencias.Count > 0),
    ];

    /// <summary>Os itens que a decisão deixa aparecer.</summary>
    public static IReadOnlyList<ItemDeRespostaDto> Visiveis(IEnumerable<ItemDeRespostaDto> itens, IPermissoesDaProjecao decisoes)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(decisoes);

        return [.. itens.Where(decisoes.ItemSai)];
    }

    /// <summary>O dado com a resposta dada a ele, na forma do cadastro que a banca abre; sem resposta, sai sem valor.</summary>
    internal static ItemDeRespostaDto RespondidoOuNao(DadoDoProcesso dado, JsonElement? resposta) => Montar(dado,
        resposta is { } bruto && Respondido(bruto) ? ValorQueSai(dado, bruto, FormaDoIdentificador.CadastroDaBanca) : null, podeRevelar: false);

    private static ItemDeRespostaDto? Item(DadoDoProcesso dado, JsonElement bruto, bool podeRevelar, FormaDoIdentificador formaDoIdentificador) =>
        dado.EhIdentificador && !Respondido(bruto) ? null : Montar(dado, ValorQueSai(dado, bruto, formaDoIdentificador), podeRevelar);

    private static ItemDeRespostaDto Montar(DadoDoProcesso dado, JsonElement? valor, bool podeRevelar) =>
        new(dado.Classificacao, dado.BaseLegal)
        {
            DadoCodigo = dado.Codigo,
            Rotulo = dado.Rotulo,
            Descricao = dado.Descricao,
            Tipo = CodigoComRotulo<FormaDoValorDoItem>.De(dado.Forma),
            Componente = CodigoComRotulo<ExibicaoDoValorDoItem>.De(dado.Exibicao),
            Valor = valor,
            Ordem = dado.Ordem,
            PodeRevelar = dado.EhIdentificador && podeRevelar,
        };

    /// <remarks>
    /// Fora do cadastro que a banca abre, o CPF sai sempre mascarado, qualquer que seja a classificação congelada: o completo só sai
    /// pela revelação. Assim, reclassificar o CPF não abre o valor a quem consulta os dados da classe.
    /// </remarks>
    private static JsonElement ValorQueSai(DadoDoProcesso dado, JsonElement bruto, FormaDoIdentificador formaDoIdentificador)
    {
        bool cpfRespondido = dado.EhCpf && Respondido(bruto);
        if (formaDoIdentificador == FormaDoIdentificador.CadastroDaBanca)
        {
            return cpfRespondido ? JsonSerializer.SerializeToElement(CpfNoCadastro.ComoAparece(Texto(bruto)) ?? MascaraTotal) : ValorNaFormaDoTipo(dado, bruto);
        }

        return cpfRespondido || (dado.EhIdentificador && formaDoIdentificador != FormaDoIdentificador.Completo)
            ? Mascarado(bruto, dado.EhCpf)
            : ValorNaFormaDoTipo(dado, bruto);
    }

    private static bool Respondido(JsonElement bruto) => bruto.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => false,
        JsonValueKind.String => !string.IsNullOrWhiteSpace(bruto.GetString()),
        _ => true,
    };

    private static JsonElement Mascarado(JsonElement bruto, bool ehCpf)
    {
        string mascara = ehCpf && Cpf.Criar(Texto(bruto)) is { IsSuccess: true } cpf ? cpf.Value!.Mascarado : MascaraTotal;

        return JsonSerializer.SerializeToElement(mascara);
    }

    private static string? Texto(JsonElement bruto) => bruto.ValueKind == JsonValueKind.String ? bruto.GetString() : null;

    private static JsonElement ValorNaFormaDoTipo(DadoDoProcesso dado, JsonElement bruto) => dado.Forma switch
    {
        FormaDoValorDoItem.Numero => bruto.ValueKind == JsonValueKind.Number ? JsonSerializer.SerializeToElement(bruto.GetRawText()) : bruto,
        FormaDoValorDoItem.Opcao => bruto.ValueKind == JsonValueKind.String ? Opcao(dado, bruto.GetString()!) : bruto,
        FormaDoValorDoItem.Opcoes => bruto.ValueKind == JsonValueKind.Array
            ? JsonSerializer.SerializeToElement(bruto.EnumerateArray().Where(static v => v.ValueKind == JsonValueKind.String).Select(v => Opcao(dado, v.GetString()!)))
            : bruto,
        FormaDoValorDoItem.Endereco => EnderecoDeclarado.TentarLer(bruto, out EnderecoDeclarado endereco) ? Endereco(endereco) : bruto,
        _ => bruto,
    };

    private static JsonElement Opcao(DadoDoProcesso dado, string codigo) =>
        JsonSerializer.SerializeToElement(new { codigo, rotulo = dado.Opcoes.GetValueOrDefault(codigo, codigo) });

    private static JsonElement Endereco(EnderecoDeclarado e) => JsonSerializer.SerializeToElement(new
    {
        cep = e.Cep,
        logradouro = e.Logradouro,
        numero = e.Numero,
        complemento = e.Complemento,
        bairro = e.Bairro,
        municipio = e.CidadeNome,
        municipioCodigoIbge = e.CidadeCodigoIbge,
        uf = e.CidadeUf,
        ufNome = UnidadesFederativas.PorSigla(e.CidadeUf)?.Nome,
    });
}
