namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using System.Text.Json;

using Domain.Entities;
using Domain.Errors;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Compõe as recusas independentes do envio sobre o preenchimento final, antes de qualquer gravação.</summary>
public sealed class ConferenciaDoEnvioDaInscricao(
    ConferenciaDoEnderecoDaInscricao enderecos,
    ConferenciaDosMunicipiosDaInscricao municipios,
    DocumentosEnviadosDaInscricao documentos,
    IResolvedorFusoInstitucional fuso,
    IUserContext usuario)
{
    public async Task<Result<EnvioConferido>> ConferirAsync(EnvioPreparado pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        CorpoDoRascunho mesclado = Mesclar(pedido);
        List<FieldError> recusas = RecusasIniciais(pedido);
        if (recusas.Any(static r => r.Error.Code == InscricaoErrorCodes.GrupoIdDuplicado))
        {
            return Result<EnvioConferido>.ValidationFailure(recusas);
        }

        HashSet<string> camposRecusados = [.. recusas.Select(static r => r.Field).OfType<string>()];
        return await ConferirAvaliacaoAsync(pedido, mesclado, recusas, camposRecusados, cancellationToken).ConfigureAwait(false);
    }

    private static List<FieldError> RecusasIniciais(EnvioPreparado pedido) =>
    [
        .. PreenchimentoDoCandidato.RecusasDeForma(pedido.Recebido.Respostas, pedido.Recebido.Grupos, pedido.Contexto.Admitidas).Where(static r => !PreenchimentoDoCandidato.EhRecusaDeValor(r)),
        .. pedido.Inscricao.RecusasDoEnderecoEnviado(pedido.Recebido.Respostas, pedido.Contexto.Admitidas),
    ];

    private async Task<Result<EnvioConferido>> ConferirAvaliacaoAsync(
        EnvioPreparado pedido, CorpoDoRascunho mesclado, List<FieldError> recusas, HashSet<string> camposRecusados, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, JsonElement> conferiveis = mesclado.Respostas.Where(r => !camposRecusados.Contains(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
        ConferenciaDosEnderecos endereco = await enderecos.ConferirAsync(conferiveis, pedido.Contexto.Admitidas, aoEnviar: true, cancellationToken).ConfigureAwait(false);
        recusas.AddRange(endereco.Recusas);
        Result<TimeZoneInfo> resolvido = fuso.Resolver();
        return resolvido.IsFailure
            ? Result<EnvioConferido>.Failure(resolvido.Error!)
            : await AvaliarAsync(PrepararAvaliacao(pedido, mesclado, endereco, resolvido.Value!),
                recusas, camposRecusados, cancellationToken).ConfigureAwait(false);
    }

    private static AvaliacaoDoEnvio PrepararAvaliacao(EnvioPreparado pedido, CorpoDoRascunho mesclado, ConferenciaDosEnderecos endereco, TimeZoneInfo fuso)
    {
        EnvioDasRespostas envio = new(pedido.Instante, fuso);
        DateOnly? dia = DerivadosDoSistemaInscricao.IdadeCitada(pedido.Contexto.Configuracao)
            && pedido.Contexto.Admitidas.Formularios.FormularioDoDado(DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio) is not null
                ? DerivadosDoSistemaInscricao.DiaDaIdade(pedido.Inscricao, envio.Dia) : null;
        DerivadosCalculados derivados = DerivadosDoSistemaInscricao.Calcular(mesclado.Respostas, pedido.Contexto.DatasDeReferenciaDosDados, endereco, dia, pedido.Inscricao.Formulario);
        return new AvaliacaoDoEnvio(pedido, mesclado, endereco, derivados, envio);
    }

    private async Task<Result<EnvioConferido>> AvaliarAsync(
        AvaliacaoDoEnvio entrada, List<FieldError> recusas, HashSet<string> camposRecusados, CancellationToken cancellationToken)
    {
        ArquivosDaInscricao arquivos = await documentos.CarregarAsync(entrada.Pedido.Inscricao.Id, entrada.Pedido.Correcoes, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = AvaliacaoDaInscricaoPorOpcao.Avaliar(entrada.Pedido.Contexto, EntradaDaAvaliacaoDaInscricao.Montar(
            DerivadosDoSistemaInscricao.ComOsDerivados(entrada.Pedido.Contexto.Admitidas.Definicoes), new EntradaDaAvaliacaoDaInscricao(entrada.Mesclado.Respostas,
            CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(entrada.Mesclado.Grupos), entrada.Pedido.Inscricao.Formulario.Preenchimento), DadosConhecidos(entrada.Derivados),
            AvaliacaoDaInscricao.CodigosDasPaginasAvaliadas(entrada.Pedido.Contexto.Configuracao),
            entrada.Envio, arquivos.ApresentacoesVerificadas(), NaFaseDaInscricao: true)));
        return avaliacao.IsFailure
            ? Result<EnvioConferido>.Failure(avaliacao.Error!)
            : await ConferirMunicipiosAsync(entrada, arquivos.ParaOEnvio(avaliacao.Value!.Documentos, entrada.Mesclado.Grupos), avaliacao.Value!, recusas, camposRecusados, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioConferido>> ConferirMunicipiosAsync(
        AvaliacaoDoEnvio entrada, ArquivosDaInscricao arquivos, ResultadoDaAvaliacaoDaInscricao avaliacao,
        List<FieldError> recusas, HashSet<string> camposRecusados, CancellationToken cancellationToken)
    {
        recusas.AddRange(RecusasDosValores(entrada, avaliacao.Formulario));
        camposRecusados = AtualizarRecusasVisiveis(recusas, avaliacao.Formulario);
        ResultadoDaConferenciaDosMunicipios conferidos = await municipios.ConferirAsync(
            entrada.Pedido.Contexto.Configuracao.Definicao, entrada.Pedido.Contexto.Admitidas, avaliacao.Formulario,
            entrada.Mesclado.Respostas, entrada.Mesclado.Grupos, camposRecusados, cancellationToken).ConfigureAwait(false);
        RespostasAdmitidas admitidas = entrada.Pedido.Contexto.Admitidas with { NomeCivilDoLogin = usuario.NomeCompleto, NomeSocialDoLogin = usuario.NomeSocial };
        recusas.AddRange(RecusasFinais(entrada, arquivos, avaliacao, conferidos, admitidas, recusas));
        return ResultadoDaConferencia(entrada, arquivos, avaliacao, conferidos, admitidas, recusas);
    }

    private static Result<EnvioConferido> ResultadoDaConferencia(
        AvaliacaoDoEnvio entrada, ArquivosDaInscricao arquivos, ResultadoDaAvaliacaoDaInscricao avaliacao,
        ResultadoDaConferenciaDosMunicipios conferidos, RespostasAdmitidas admitidas, List<FieldError> recusas)
    {
        if (recusas.Count > 0) return Result<EnvioConferido>.ValidationFailure([.. recusas]);
        return (entrada.Endereco.GeoIndisponivel ?? conferidos.GeoIndisponivel) is { } indisponivel
            ? Result<EnvioConferido>.Failure(indisponivel)
            : Result<EnvioConferido>.Success(new EnvioConferido(entrada, arquivos, avaliacao, conferidos, admitidas));
    }

    private static List<FieldError> RecusasDosValores(AvaliacaoDoEnvio entrada, AvaliacaoFormulario formulario) =>
        PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(
            PreenchimentoDoCandidato.RecusasDeForma(RespostasParaConferencia(entrada), GruposParaConferencia(entrada), entrada.Pedido.Contexto.Admitidas, envio: true)
                .Where(PreenchimentoDoCandidato.EhRecusaDeValor), formulario);

    private static HashSet<string> AtualizarRecusasVisiveis(List<FieldError> recusas, AvaliacaoFormulario avaliacao)
    {
        List<FieldError> aplicaveis = PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(recusas, avaliacao);
        recusas.Clear();
        recusas.AddRange(aplicaveis);
        return [.. recusas.Select(static r => r.Field).OfType<string>()];
    }

    private static IEnumerable<FieldError> RecusasFinais(
        AvaliacaoDoEnvio entrada, ArquivosDaInscricao arquivos, ResultadoDaAvaliacaoDaInscricao avaliacao, ResultadoDaConferenciaDosMunicipios municipiosConferidos, RespostasAdmitidas admitidas, IReadOnlyList<FieldError> recusasAnteriores)
    {
        EnvioPreparado pedido = entrada.Pedido;
        DependenciaDoGeo? dependencia = entrada.Endereco.GeoIndisponivel is null ? null
            : new DependenciaDoGeo(pedido.Contexto.Configuracao.Definicao, entrada.Derivados.Indeterminados, CaminhosRespondidos(entrada.Mesclado));
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(pedido.Request.OfertaCursoId, pedido.Request.OfertaCursoSegundaOpcaoId, pedido.Request.OfertaCursoListaDeEsperaId);
        return pedido.Inscricao.RecusasDoEnvio(PreenchimentoDoCandidato.ParaValidacao(opcoes, pedido.Recebido.Respostas, pedido.Recebido.Grupos, pedido.Recebido.Aceites), admitidas,
                new ApuracaoDoEnvio(avaliacao, entrada.Derivados.Valores, DerivadosDoSistemaInscricao.DefinicoesDasRespostas, []), arquivos.EmVerificacao())
            .Concat(ModalidadesDoEnvio.DaAvaliacao(dependencia?.SemAsModalidadesDoGeo(avaliacao,
                pedido.Contexto.ConfiguracaoDaPrimeiraOpcao, pedido.Contexto.ConfiguracaoDaSegundaOpcao) ?? avaliacao, opcoes).Recusas(opcoes, admitidas))
            .Concat(RecusasDoFormulario(entrada, avaliacao, municipiosConferidos, admitidas, dependencia, recusasAnteriores))
            .Concat(municipiosConferidos.Recusas);
    }

    private static IEnumerable<FieldError> RecusasDoFormulario(
        AvaliacaoDoEnvio entrada, ResultadoDaAvaliacaoDaInscricao avaliacao, ResultadoDaConferenciaDosMunicipios municipiosConferidos,
        RespostasAdmitidas admitidas, DependenciaDoGeo? dependencia, IReadOnlyList<FieldError> recusasAnteriores)
    {
        bool nomeSocialRecusado = ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(entrada.Mesclado.Respostas, admitidas).Any();
        HashSet<string> camposDoGeo = [.. municipiosConferidos.Recusas.Select(static r => r.Field).OfType<string>()];
        return VeredictoDeSubmissao.AvaliarDistinguindoOGeo(AvaliacaoDaInscricao.DosFormulariosAvaliados(entrada.Pedido.Contexto.Configuracao, avaliacao.Formulario),
                    admitidas.Termos, entrada.Pedido.Recebido.Aceites, entrada.Envio.Dia, dependencia)
                .Where(static r => !r.DependeDoGeo).Select(static r => r.Recusa)
                .Where(e => !nomeSocialRecusado || !string.Equals(e.Field, ConjuntoBasicoDaInscricao.NomeSocial, StringComparison.Ordinal))
                .Where(e => e.Field is null || !camposDoGeo.Contains(e.Field))
                .Where(e => ManterRecusa(e, recusasAnteriores));
    }

    internal static bool ManterRecusa(FieldError recusa, IReadOnlyList<FieldError> anteriores) =>
        (recusa.Error.Code != InscricaoErrorCodes.ItemObrigatorioAusente || !OpcaoRecusada(recusa.Field, anteriores))
        && (recusa.Error.Code != InscricaoErrorCodes.RespostaInvalida || !anteriores.Any(r => r.Field == recusa.Field && r.Error.Code == InscricaoErrorCodes.ValorForaDoTipo));

    private static bool OpcaoRecusada(string? campo, IReadOnlyList<FieldError> recusas) => campo is not null && recusas.Any(r =>
        (r.Error.Code == InscricaoErrorCodes.OpcaoNaoPermitida || r.Error.Code == InscricaoErrorCodes.ValorForaDoTipo) && r.Field is { } caminho
        && (string.Equals(caminho, campo, StringComparison.Ordinal) || caminho.StartsWith(campo + "[", StringComparison.Ordinal)));

    private static Dictionary<string, JsonElement> RespostasParaConferencia(AvaliacaoDoEnvio entrada) =>
        entrada.Mesclado.Respostas.ToDictionary(static r => r.Key, r =>
            !entrada.Pedido.Recebido.Respostas.ContainsKey(r.Key)
            && entrada.Pedido.Contexto.Admitidas.Definicoes.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) && definicao.EhMunicipio
                ? ValorDeMunicipio.ComoCodigo(r.Value) : r.Value, StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposParaConferencia(AvaliacaoDoEnvio entrada) =>
        entrada.Mesclado.Grupos.ToDictionary(static g => g.Key, g => entrada.Pedido.Recebido.Grupos.ContainsKey(g.Key) ? g.Value
            : (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Value.Select(o => o with
            {
                Respostas = o.Respostas.ToDictionary(static r => r.Key, r =>
                    entrada.Pedido.Contexto.Admitidas.Definicoes.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) && definicao.EhMunicipio
                        ? ValorDeMunicipio.ComoCodigo(r.Value) : r.Value, StringComparer.Ordinal),
            })], StringComparer.Ordinal);

    private static CorpoDoRascunho Mesclar(EnvioPreparado pedido) => new(
        new Dictionary<string, JsonElement>(pedido.Inscricao.Formulario.Preenchimento.RespostasAposMesclar(pedido.Recebido.Respostas), StringComparer.Ordinal),
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(pedido.Inscricao.Formulario.Preenchimento.GruposAposMesclar(pedido.Recebido.Grupos), StringComparer.Ordinal),
        pedido.Recebido.Aceites);

    private static Dictionary<string, DadoResolvido> DadosConhecidos(DerivadosCalculados derivados)
    {
        Dictionary<string, DadoResolvido> dados = derivados.Valores.ToDictionary(static d => d.Key, static d => DadoResolvido.Resolvido(d.Value), StringComparer.Ordinal);
        foreach (string indeterminado in derivados.Indeterminados)
        {
            dados[indeterminado] = DadoResolvido.Indeterminado();
        }
        return dados;
    }

    private static HashSet<string> CaminhosRespondidos(CorpoDoRascunho preenchimento) =>
    [
        .. preenchimento.Respostas.Where(static r => !RespostaDeCampo.EstaVazia(r.Value)).Select(static r => r.Key),
        .. preenchimento.Grupos.SelectMany(static g => g.Value.SelectMany(o => o.Respostas
            .Where(static r => !RespostaDeCampo.EstaVazia(r.Value)).Select(r => $"{g.Key}.{o.Id}.{r.Key}"))),
    ];
}

/// <summary>O preenchimento mesclado e os dados usados para avaliar o envio, no mesmo dia institucional.</summary>
public sealed record AvaliacaoDoEnvio(
    EnvioPreparado Pedido, CorpoDoRascunho Mesclado, ConferenciaDosEnderecos Endereco, DerivadosCalculados Derivados, EnvioDasRespostas Envio);

/// <summary>O envio sem recusas, com os documentos e os municípios conferidos para registrar a evidência.</summary>
public sealed record EnvioConferido(
    AvaliacaoDoEnvio Entrada, ArquivosDaInscricao Arquivos, ResultadoDaAvaliacaoDaInscricao Avaliacao, ResultadoDaConferenciaDosMunicipios Municipios, RespostasAdmitidas Admitidas);
