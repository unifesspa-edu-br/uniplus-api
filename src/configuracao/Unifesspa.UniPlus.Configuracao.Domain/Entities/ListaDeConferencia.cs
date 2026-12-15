namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed record ItemDaListaDeclarado(string? Chave, string? Texto, IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? Condicoes = null);

public sealed class ListaDeConferencia : EntityBase, IAuditableEntity
{
    public const int CodigoMaxLength = 60;
    public const int NomeMaxLength = 200;
    public const int DescricaoMaxLength = 1000;
    private static readonly CampoDeCodigo CampoCodigo = new("Código da lista", CodigoMaxLength, ListaDeConferenciaErrorCodes.CodigoObrigatorio, ListaDeConferenciaErrorCodes.CodigoFormatoInvalido);
    private readonly List<ItemDaListaDeConferencia> _itens = [];
    public string Codigo { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;
    public string? Descricao { get; private set; }
    public bool Ativo { get; private set; }
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }
    public IReadOnlyCollection<ItemDaListaDeConferencia> Itens => [.. _itens.OrderBy(static item => item.Posicao)];
    private ListaDeConferencia() { }

    public static Result<ListaDeConferencia> Criar(string? codigo, string? nome, string? descricao, IReadOnlyList<ItemDaListaDeclarado> itens)
    {
        List<FieldError> erros = Conferir(codigo, nome, descricao, itens, true);
        if (erros.Count > 0) return Result<ListaDeConferencia>.ValidationFailure(erros);
        ListaDeConferencia lista = new() { Codigo = codigo!, Ativo = true };
        lista.Aplicar(nome ?? string.Empty, descricao, itens);
        return Result<ListaDeConferencia>.Success(lista);
    }

    public Result Atualizar(string? nome, string? descricao, IReadOnlyList<ItemDaListaDeclarado> itens)
    {
        List<FieldError> erros = Conferir(null, nome, descricao, itens, false);
        if (erros.Count > 0) return Result.ValidationFailure(erros);
        Aplicar(nome ?? string.Empty, descricao, itens);
        return Result.Success();
    }

    public Result Ativar() => MudarSituacao(true);
    public Result Desativar() => MudarSituacao(false);

    private Result MudarSituacao(bool ativa)
    {
        if (Ativo == ativa) return Result.Failure(new DomainError(ativa ? ListaDeConferenciaErrorCodes.JaAtiva : ListaDeConferenciaErrorCodes.JaDesativada, ativa ? "A lista já está ativa." : "A lista já está desativada."));
        Ativo = ativa;
        return Result.Success();
    }

    public static bool CodigoConsultavel(string? codigo) => codigo is not null
        && TextoGravavel.EhGravavel(codigo) && CampoCodigo.Recusa(codigo, "codigo") is null;

    public static List<FieldError> Conferir(string? codigo, string? nome, string? descricao, IReadOnlyList<ItemDaListaDeclarado> itens, bool criacao)
    {
        ArgumentNullException.ThrowIfNull(itens);
        HashSet<string> chaves = new(StringComparer.Ordinal);
        return [.. criacao && CampoCodigo.Recusa(codigo, "codigo") is { } erro ? new[] { erro } : [],
            .. ConferirDescritivo(nome, descricao),
            .. itens.SelectMany((item, indice) => ConferirForma(item, indice)),
            .. itens.SelectMany((item, indice) => ConferirChaveRepetida(item, indice, chaves))];
    }

    private static IEnumerable<FieldError> ConferirDescritivo(string? nome, string? descricao) =>
    [
        .. TextoGravavel.Recusar("nome", nome, ListaDeConferenciaErrorCodes.TextoNaoGravavel),
        .. string.IsNullOrWhiteSpace(nome) ? new[] { new FieldError("nome", new DomainError(ListaDeConferenciaErrorCodes.NomeObrigatorio, "Informe o nome da lista.")) } : [],
        .. nome?.Trim().Length > NomeMaxLength ? new[] { new FieldError("nome", new DomainError(ListaDeConferenciaErrorCodes.NomeTamanho, $"O nome tem até {NomeMaxLength} caracteres.")) } : [],
        .. TextoGravavel.Recusar("descricao", descricao, ListaDeConferenciaErrorCodes.TextoNaoGravavel),
        .. FormaDoItem.TextoOpcional(descricao)?.Length > DescricaoMaxLength ? new[] { new FieldError("descricao", new DomainError(ListaDeConferenciaErrorCodes.DescricaoTamanho, $"A descrição tem até {DescricaoMaxLength} caracteres.")) } : [],
    ];

    private static IEnumerable<FieldError> ConferirForma(ItemDaListaDeclarado? item, int indice)
    {
        string caminho = $"itens[{indice}]";
        if (item is null) return [new(caminho, new DomainError(ListaDeConferenciaErrorCodes.ItemVazio, "O item da lista não pode ser vazio."))];
        Result<ChaveLocal> chave = ChaveLocal.Criar(item.Chave);
        return [.. chave.IsFailure ? new[] { new FieldError($"{caminho}.chave", chave.Error!) } : [],
            .. TextoGravavel.Recusar($"{caminho}.texto", item.Texto, ListaDeConferenciaErrorCodes.TextoNaoGravavel),
            .. !TextoDoItemDeConferencia.Informado(item.Texto) ? new[] { new FieldError($"{caminho}.texto", new DomainError(ListaDeConferenciaErrorCodes.TextoObrigatorio, "Informe o texto do item.")) } : [],
            .. TextoDoItemDeConferencia.Informado(item.Texto) && !TextoDoItemDeConferencia.DentroDoLimite(item.Texto) ? new[] { new FieldError($"{caminho}.texto", new DomainError(ListaDeConferenciaErrorCodes.TextoTamanho, "O texto do item tem até 500 caracteres.")) } : [],
            .. ConferirCondicoes(item, indice)];
    }

    private static IEnumerable<FieldError> ConferirCondicoes(ItemDaListaDeclarado item, int indice)
    {
        string caminho = $"itens[{indice}].condicoes";
        IEnumerable<FieldError> valores = ConferirValores(item, indice);
        FieldError[] recusas = [.. valores];
        string[] invalidos = [.. CaminhosDeUnicodeInvalido(item, indice)];
        IEnumerable<FieldError> erros = LeituraDasCondicoesDoItem.LerEntrada(item.Condicoes, caminho).Recusas
            .Where(erro => !(erro.Field is not null && invalidos.Contains(erro.Field, StringComparer.Ordinal) && erro.Error.Code == "CondicaoDnf.FormaIncoerenteComOperador"))
            .Concat(recusas);
        return erros.OrderBy(erro => PosicaoDaCondicao(erro.Field!, caminho));
    }

    private static (int Alternativa, int Comparacao) PosicaoDaCondicao(string campo, string caminho)
    {
        if (campo == caminho) return (-1, -1);
        string[] indices = campo[(caminho.Length + 1)..].Split([']', '['], StringSplitOptions.RemoveEmptyEntries);
        int alternativa = int.Parse(indices[0], System.Globalization.CultureInfo.InvariantCulture);
        int comparacao = indices.Length > 1 && int.TryParse(indices[1], out int valor) ? valor : -1;
        return (alternativa, comparacao);
    }

    private static IEnumerable<FieldError> ConferirChaveRepetida(ItemDaListaDeclarado? item, int indice, HashSet<string> chaves)
    {
        if (item is null) return [];
        Result<ChaveLocal> chave = ChaveLocal.Criar(item.Chave);
        return chave.IsSuccess && !chaves.Add(chave.Value.Valor)
            ? [new($"itens[{indice}].chave", new DomainError(ListaDeConferenciaErrorCodes.ChaveRepetida, "A chave do item está repetida."))] : [];
    }

    private static IEnumerable<FieldError> ConferirValores(ItemDaListaDeclarado item, int indice) =>
        (item.Condicoes ?? []).SelectMany((alternativa, a) => (alternativa ?? []).SelectMany((condicao, c) =>
            RecusarValor(condicao?.Valor ?? default, $"itens[{indice}].condicoes[{a}][{c}].valor")));

    private static IEnumerable<string> CaminhosDeUnicodeInvalido(ItemDaListaDeclarado item, int indice) =>
        (item.Condicoes ?? []).SelectMany((alternativa, a) => (alternativa ?? []).SelectMany((condicao, c) =>
            condicao is not null && TemUnicodeInvalido(condicao.Valor) ? new[] { $"itens[{indice}].condicoes[{a}][{c}].valor" } : []));

    private static bool TemUnicodeInvalido(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.String => !TextoJson.TentarLer(valor, out _),
        JsonValueKind.Array => valor.EnumerateArray().Any(static e => e.ValueKind == JsonValueKind.String && !TextoJson.TentarLer(e, out _)),
        _ => false,
    };

    private static IEnumerable<FieldError> RecusarValor(JsonElement valor, string caminho)
    {
        IEnumerable<JsonElement> textos = valor.ValueKind switch
        {
            JsonValueKind.String => [valor],
            JsonValueKind.Array => valor.EnumerateArray().Where(static e => e.ValueKind == JsonValueKind.String),
            _ => [],
        };
        return textos.SelectMany(texto => TextoGravavel.Recusar(caminho,
            TextoJson.TentarLer(texto, out string? lido) ? lido : "\ud800", ListaDeConferenciaErrorCodes.TextoNaoGravavel));
    }

    private void Aplicar(string nome, string? descricao, IReadOnlyList<ItemDaListaDeclarado> itens)
    {
        Nome = nome.Trim();
        Descricao = FormaDoItem.TextoOpcional(descricao);
        List<ItemDaListaDeConferencia> mantidos = [.. itens.Select((item, indice) => Reaproveitar(item, indice))];
        _itens.Clear();
        _itens.AddRange(mantidos);
    }

    private ItemDaListaDeConferencia Reaproveitar(ItemDaListaDeclarado item, int indice)
    {
        PredicadoDnf? condicoes = LeituraDasCondicoesDoItem.LerEntrada(item.Condicoes, $"itens[{indice}].condicoes").Valor;
        ItemDaListaDeConferencia declarado = ItemDaListaDeConferencia.Criar(ChaveLocal.Criar(item.Chave).Value, item.Texto!, indice + 1, condicoes);
        ItemDaListaDeConferencia? existente = _itens.Find(i => i.Chave.Equals(declarado.Chave));
        if (existente is null) return declarado;
        existente.Assumir(declarado);
        return existente;
    }
}
