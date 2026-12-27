namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Leitura do bloco de identidade do certame: dados do edital, tipo de processo, identificador legível, identidade da unidade e apresentação dos pressupostos.
/// </summary>
internal static class LeituraDoEdital
{
    internal static string LerNome(LeitorEnvelope leitor, JsonObject payload) =>
        leitor.TextoNaoVazio(payload, "nome", "$", LimitesDoEnvelope.NomeDoProcesso);

    internal static string? LerTipoDeAtoDeReferenciaDaAnalise(LeitorEnvelope leitor, JsonObject payload) =>
        VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0068(leitor.SchemaVersion)
            ? leitor.TextoOpcional(payload, "tipoDeAtoDeReferenciaDaAnalise", "$", 128) : null;

    /// <summary>
    /// Lê e fecha a forma do tipo autocontido. O agregado vivo já carrega a
    /// mesma cópia por valor e a recanonicalização posterior prova a paridade;
    /// o decoder não consulta Configuração para validar este dado histórico.
    /// </summary>
    internal static void LerTipoProcesso(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject tipo = leitor.Objeto(payload, "tipoProcesso", "$");
        if (leitor.Falhou)
        {
            return;
        }

        leitor.ExigirChaves(tipo, "tipoProcesso", "origemId", "codigo", "nome");
        leitor.Identificador(tipo, "origemId", "tipoProcesso");
        leitor.TextoNaoVazio(tipo, "codigo", "tipoProcesso");
        leitor.TextoNaoVazio(tipo, "nome", "tipoProcesso");
    }

    /// <summary>
    /// Lê o identificador legível congelado com a versão. Nulo é forma aceita — a versão congelada
    /// sem ele —, mas um texto presente passa pela mesma regra do cadastro: um valor que o
    /// value object recusaria não sai do encoder, então achá-lo é sinal de bytes que não vieram
    /// desse caminho.
    /// </summary>
    internal static IdentificadorLegivel? LerIdentificadorLegivel(LeitorEnvelope leitor, JsonObject payload)
    {
        string? valor = leitor.TextoOpcional(payload, "identificadorLegivel", "$", FormatoKebab.ComprimentoMaximo);
        if (leitor.Falhou || valor is null)
        {
            return null;
        }

        Result<IdentificadorLegivel> identificador = IdentificadorLegivel.Criar(valor);
        return identificador.IsFailure
            ? leitor.Propagar<IdentificadorLegivel?>(identificador.Errors, "identificadorLegivel")
            : identificador.Value;
    }

    internal static DadosEdital? LerDadosEdital(LeitorEnvelope leitor, JsonObject payload, out string hashDocumento)
    {
        (string? numero, DateTimeOffset inicio, DateTimeOffset fim) = LerPeriodo(leitor, payload);
        (Guid documentoId, string hash, IReadOnlyList<AnexoDoEdital> anexos) = LerHashesDoEdital(leitor, payload);
        hashDocumento = leitor.Falhou ? string.Empty : hash;
        if (leitor.Falhou)
        {
            return null;
        }

        Result<DadosEdital> dados = DadosEdital.Criar(numero, inicio, fim, documentoId, anexos);
        return dados.IsFailure ? leitor.Propagar<DadosEdital>(dados.Error!) : dados.Value;
    }

    private static (string? Numero, DateTimeOffset Inicio, DateTimeOffset Fim) LerPeriodo(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject periodo = leitor.Objeto(payload, "periodo", "$");
        leitor.ExigirChaves(periodo, "periodo", "numero", "inicio", "fim");

        return (
            leitor.TextoOpcional(periodo, "numero", "periodo", LimitesDoEnvelope.NumeroDoAto),
            leitor.Instante(periodo, "inicio", "periodo"),
            leitor.Instante(periodo, "fim", "periodo"));
    }

    private static (Guid DocumentoId, string Hash, IReadOnlyList<AnexoDoEdital> Anexos) LerHashesDoEdital(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject hashes = leitor.Objeto(payload, "hashesEdital", "$");
        leitor.ExigirChaves(hashes, "hashesEdital", "documentoEditalId", "hashSha256", "anexos");

        return (
            leitor.Identificador(hashes, "documentoEditalId", "hashesEdital"),
            leitor.Texto(hashes, "hashSha256", "hashesEdital"),
            LerAnexosDoEdital(leitor, hashes));
    }

    /// <summary>
    /// Os anexos do edital, na ordem em que o envelope os traz. O tipo de mídia é um dos aceitos para
    /// o documento a publicar e o hash é SHA-256 em hexadecimal minúsculo: o que o encoder emite a
    /// partir de um documento confirmado nunca sai disso.
    /// </summary>
    internal static List<AnexoDoEdital> LerAnexosDoEdital(LeitorEnvelope leitor, JsonObject hashes)
    {
        JsonArray array = leitor.Array(hashes, "anexos", "hashesEdital");

        return leitor.Falhou ? [] : LerAnexosDoArray(leitor, array);
    }

    private static List<AnexoDoEdital> LerAnexosDoArray(LeitorEnvelope leitor, JsonArray array)
    {
        List<AnexoDoEdital> anexos = [];
        for (int i = 0; i < array.Count; i++)
        {
            string path = $"hashesEdital.anexos[{i}]";
            JsonObject item = leitor.ItemObjeto(array, i, path);
            AnexoDoEdital? anexo = leitor.Falhou ? null : LerAnexo(leitor, item, path);
            if (anexo is null)
            {
                return anexos;
            }
            anexos.Add(anexo);
        }
        return anexos;
    }

    private static AnexoDoEdital? LerAnexo(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(item, path, "anexoId", "documentoId", "nomeArquivo", "tipoDeMidia", "tamanhoBytes", "hashSha256");
        Guid anexoId = leitor.Identificador(item, "anexoId", path);
        Guid documentoId = leitor.Identificador(item, "documentoId", path);
        string nome = leitor.TextoNaoVazio(item, "nomeArquivo", path, AnexoDoEdital.NomeArquivoMaxLength);
        string tipoDeMidia = leitor.Texto(item, "tipoDeMidia", path);
        int tamanho = leitor.Inteiro(item, "tamanhoBytes", path);
        string hash = leitor.Texto(item, "hashSha256", path);
        if (leitor.Falhou)
        {
            return null;
        }
        return FormatoAceito(tipoDeMidia, tamanho, hash) is { } formato
            ? new AnexoDoEdital(anexoId, documentoId, nome, formato, tamanho, hash)
            : leitor.Recusar<AnexoDoEdital?>(AnexoForaDoAceito(path));
    }

    private static string AnexoForaDoAceito(string path) =>
        $"'{path}' com tipo de mídia fora dos aceitos, tamanho que não é positivo ou hash que não é SHA-256 em hexadecimal minúsculo.";

    private static FormatoDeDocumento? FormatoAceito(string tipoDeMidia, int tamanho, string hash) =>
        tamanho > 0 && LeituraDasExigencias.EhSha256Hexadecimal(hash) ? FormatosDeDocumento.DoTipoDeMidia(tipoDeMidia) : null;

    /// <summary>
    /// A identidade da Unidade administradora: lida e validada para fechar a gramática, mas
    /// <b>não é propagada</b> — mesmo raciocínio de <c>origemCandidatos</c> em
    /// <see cref="LeituraDoCronograma.LerCronogramaFases"/>. É atributo de raiz do agregado
    /// (<c>ProcessoSeletivo.UnidadeAdministradoraOrigemId</c>/<c>Identidade.UnidadeAdministradora</c>), imutável
    /// após a criação: nenhum <c>Definir*</c> a altera e não há operação de re-bind.
    /// </summary>
    /// <remarks>
    /// A cidade (ADR-0090) é opcional all-or-nothing: nula para processos
    /// congelados sem cidade, trio completo e coerente para os demais. O decoder
    /// reconfirma a bicondicional e o formato via <see cref="ReferenciaCidadeGeo.Validar"/> —
    /// mesmo raciocínio de <see cref="LeituraDaDivulgacaoETaxa.LerDivulgacao"/>/<see cref="LeituraDaDivulgacaoETaxa.LerTaxaInscricao"/>:
    /// um trio parcial nunca sai do encoder (<c>UnidadeAdministradoraSnapshot</c> só existe com
    /// cidade completa ou nenhuma), então achar um é sinal de bytes que não vieram desse caminho.
    /// </remarks>
    internal static void LerIdentidadesUnidade(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject bloco = leitor.Objeto(payload, "identidadesUnidade", "$");
        if (leitor.Falhou)
        {
            return;
        }

        leitor.ExigirChaves(bloco, "identidadesUnidade", "administradora");
        JsonObject administradora = leitor.Objeto(bloco, "administradora", "identidadesUnidade");
        if (leitor.Falhou)
        {
            return;
        }

        LerAdministradora(leitor, administradora);
    }

    private static void LerAdministradora(LeitorEnvelope leitor, JsonObject administradora)
    {
        const string path = "identidadesUnidade.administradora";
        leitor.ExigirChaves(administradora, path, "origemId", "sigla", "codigo", "identificadorNoEnderecoWeb", "nome", "tipo", "cidadeCodigoIbge", "cidadeNome", "cidadeUf");

        leitor.Identificador(administradora, "origemId", path);
        leitor.TextoNaoVazio(administradora, "sigla", path, LimitesDoEnvelope.UnidadeAdministradoraSigla);
        leitor.TextoNaoVazio(administradora, "codigo", path, LimitesDoEnvelope.UnidadeAdministradoraCodigo);
        leitor.TextoNaoVazio(administradora, "identificadorNoEnderecoWeb", path, LimitesDoEnvelope.UnidadeAdministradoraIdentificadorNoEnderecoWeb);
        leitor.TextoNaoVazio(administradora, "nome", path, LimitesDoEnvelope.UnidadeAdministradoraNome);
        leitor.TextoNaoVazio(administradora, "tipo", path, LimitesDoEnvelope.UnidadeAdministradoraTipo);
        LerCidadeDaAdministradora(leitor, administradora, path);
    }

    private static void LerCidadeDaAdministradora(LeitorEnvelope leitor, JsonObject administradora, string path)
    {
        string? cidadeCodigoIbge = leitor.TextoOpcional(administradora, "cidadeCodigoIbge", path, LimitesDoEnvelope.UnidadeAdministradoraCidadeCodigoIbge);
        string? cidadeNome = leitor.TextoOpcional(administradora, "cidadeNome", path, LimitesDoEnvelope.UnidadeAdministradoraCidadeNome);
        string? cidadeUf = leitor.TextoOpcional(administradora, "cidadeUf", path, LimitesDoEnvelope.UnidadeAdministradoraCidadeUf);
        if (!leitor.Falhou)
        {
            ConferirCidade(leitor, cidadeCodigoIbge, cidadeNome, cidadeUf, path);
        }
    }

    private static void ConferirCidade(LeitorEnvelope leitor, string? codigoIbge, string? nome, string? uf, string caminho)
    {
        bool algumPresente = codigoIbge is not null || nome is not null || uf is not null;
        bool todosPresentes = codigoIbge is not null && nome is not null && uf is not null;
        if (algumPresente && !todosPresentes)
        {
            leitor.Recusar<object>("'identidadesUnidade.administradora' tem cidade parcialmente preenchida — código IBGE, nome e UF têm de vir juntos ou nenhum.");
            return;
        }

        if (todosPresentes && ReferenciaCidadeGeo.Validar(codigoIbge, nome, uf) is { IsFailure: true } cidadeInvalida)
        {
            leitor.Propagar<object?>(cidadeInvalida.Errors, caminho);
        }
    }

    /// <summary>
    /// O rótulo e o tipo de campo de cada dado que as regras citam e nenhum formulário pergunta. O tipo é
    /// um dos que o formulário apresenta, ou nulo; o código, um só por item.
    /// </summary>
    internal static Dictionary<string, ApresentacaoDoDado> LerApresentacaoDosPressupostos(LeitorEnvelope leitor, JsonObject payload)
    {
        Dictionary<string, ApresentacaoDoDado> apresentacao = new(StringComparer.Ordinal);
        JsonArray array = leitor.Falhou ? new JsonArray() : leitor.Array(payload, "dadosCitadosSemPergunta", "$");
        for (int i = 0; !leitor.Falhou && i < array.Count; i++)
        {
            if (!AdicionarApresentacao(leitor, array, i, apresentacao))
            {
                break;
            }
        }

        return apresentacao;
    }

    private static bool AdicionarApresentacao(
        LeitorEnvelope leitor, JsonArray array, int posicao, Dictionary<string, ApresentacaoDoDado> apresentacao)
    {
        ApresentacaoDoDado? dado = LerApresentacao(
            leitor, leitor.ItemObjeto(array, posicao, "dadosCitadosSemPergunta"), $"dadosCitadosSemPergunta[{posicao}]");
        if (dado is null)
        {
            return false;
        }

        if (apresentacao.TryAdd(dado.DadoCodigo, dado))
        {
            return true;
        }

        leitor.Recusar<object>("Envelope malformado em 'dadosCitadosSemPergunta': um dado aparece mais de uma vez.");
        return false;
    }

    private static ApresentacaoDoDado? LerApresentacao(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(item, path, "codigoDoDado", "rotulo", "tipoDeCampo");
        string dadoCodigo = leitor.TextoNaoVazio(item, "codigoDoDado", path, FormaDoItem.DadoCodigoMaxLength);
        string rotulo = leitor.TextoNaoVazio(item, "rotulo", path, LimitesDoEnvelope.NomeDeCadastro);
        string? tipo = leitor.TextoOpcional(item, "tipoDeCampo", path, LimitesDoEnvelope.Token);
        if (leitor.Falhou)
        {
            return null;
        }

        TipoDeCampo tipoLido = default;
        return tipo is not null && !CatalogoDe<TipoDeCampo>.TentarObter(tipo, out tipoLido)
            ? leitor.Recusar<ApresentacaoDoDado?>(TipoDeCampoForaDoCatalogo(path))
            : new ApresentacaoDoDado(dadoCodigo, rotulo, tipo is null ? null : tipoLido);
    }

    private static string TipoDeCampoForaDoCatalogo(string path) =>
        $"Envelope malformado em '{path}.tipoDeCampo': o tipo de campo não é um dos códigos aceitos: "
        + $"{string.Join(", ", CatalogoDe<TipoDeCampo>.Todos().Select(static d => d.Codigo))}.";
}
