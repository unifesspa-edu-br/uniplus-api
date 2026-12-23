namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;

/// <summary>
/// Prepara a substituição por uma pessoa que só consta na portaria geral: inclui a pessoa como suplente da banca, designa-a e
/// registra a substituição com as mesmas conferências da confirmação que valem para o suplente. Nada é gravado aqui: quem
/// chama grava tudo junto ou nada.
/// </summary>
public sealed class SubstituicaoComSuplenteDaPortaria(IComposicaoDaBancaRepository repositorio, LeituraDaDesignacao leitura,
    AutoriaDoAto autoria, ICifradorDeTextoSensivel cifrador)
{
    /// <summary>A designação do suplente e a substituição, prontas para gravar.</summary>
    internal sealed record Preparada(DesignacaoNaBanca Suplente, SubstituicaoNaBanca Substituicao);

    private sealed record Entrada(BancasPublicadas? Publicadas, BancaResolvida? Banca, PessoaDaBanca? Pessoa,
        PortariaDeDesignacao? Portaria, DateTimeOffset Instante)
    {
        /// <summary>Os identificadores do ato; quando a portaria ou a configuração faltam, valem só para conferir, nunca para gravar.</summary>
        internal (Guid PortariaId, Guid VersaoConfiguracaoId) Ato { get; } =
            (Portaria?.Id ?? Guid.CreateVersion7(), Publicadas?.VersaoConfiguracaoId ?? Guid.CreateVersion7());
    }

    internal async Task<Result<Preparada>> PrepararAsync(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao,
        CancellationToken cancellationToken)
    {
        Result<BancasPublicadas?> lida = await leitura.BancasPublicadasAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) { return Result<Preparada>.Failure(lida.Error!); }
        List<FieldError> erros = [];
        Entrada entrada = await ConferirEntradaAsync(comando, lida.Value, erros, cancellationToken).ConfigureAwait(false);
        (List<FieldError> recusas, DesignacaoNaBanca? suplente) = await ConferirComposicaoAsync(comando, composicao, entrada, cancellationToken).ConfigureAwait(false);
        erros.AddRange(recusas);
        return erros.Count > 0 || suplente is null ? Result<Preparada>.ValidationFailure(erros) :
            await FinalizarAsync(comando, composicao, (suplente, entrada), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Entrada> ConferirEntradaAsync(RegistrarSubstituicaoNaBancaCommand comando, BancasPublicadas? publicadas,
        List<FieldError> erros, CancellationToken cancellationToken)
    {
        SuplenteDaPortaria novo = comando.Substituta.SuplenteDaPortaria!;
        BancaResolvida? banca = publicadas?.Bancas.Buscar(comando.BancaId) is { Composicao: not null } publicada ? publicada : null;
        Result<PortariaDeDesignacao> portaria = await PortariaAsync(comando, novo, cancellationToken).ConfigureAwait(false);
        PessoaDaBanca? pessoa = PessoaDe(novo);
        erros.AddRange(ErrosDaEntrada(novo, banca, portaria));
        if (pessoa is not null && await leitura.TemInscricaoEnviadaAsync(pessoa, comando.ProcessoId, cancellationToken).ConfigureAwait(false))
        { erros.Add(new(null, ComposicaoDaBancaErrors.ImpedidaPorInscricaoNoProcesso())); }
        return new Entrada(publicadas, banca, pessoa, portaria.IsSuccess ? portaria.Value : null, autoria.Agora());
    }

    private async Task<Result<PortariaDeDesignacao>> PortariaAsync(RegistrarSubstituicaoNaBancaCommand comando, SuplenteDaPortaria novo,
        CancellationToken cancellationToken)
    {
        Result<PortariaDeDesignacao> candidata = PortariaDeDesignacao.Criar(comando.ProcessoId, novo.NumeroDaPortaria);
        if (candidata.IsFailure) { return candidata; }
        PortariaDeDesignacao? existente = await repositorio.ObterPortariaAsync(comando.ProcessoId, candidata.Value!.Numero, cancellationToken).ConfigureAwait(false);
        return existente is null ? candidata : Result<PortariaDeDesignacao>.Success(existente);
    }

    private static PessoaDaBanca? PessoaDe(SuplenteDaPortaria novo) =>
        PessoaDaBanca.IdentificadorValido(novo.Emissor) && PessoaDaBanca.IdentificadorValido(novo.ContaId) ? new(novo.Emissor, novo.ContaId, novo.Nome) : null;

    private static IEnumerable<FieldError> ErrosDaEntrada(SuplenteDaPortaria novo, BancaResolvida? banca, Result<PortariaDeDesignacao> portaria)
    {
        if (banca is null) { yield return new(null, ComposicaoDaBancaErrors.ConfiguracaoNaoPublicada()); }
        if (portaria.IsFailure) { yield return new("suplenteDaPortaria.numeroDaPortaria", portaria.Error!); }
        if (!PessoaDaBanca.IdentificadorValido(novo.Emissor)) { yield return new("suplenteDaPortaria.emissor", ComposicaoDaBancaErrors.IdentificacaoDaPessoaInvalida()); }
        if (!PessoaDaBanca.IdentificadorValido(novo.ContaId)) { yield return new("suplenteDaPortaria.contaId", ComposicaoDaBancaErrors.IdentificacaoDaPessoaInvalida()); }
    }

    private async Task<(List<FieldError> Erros, DesignacaoNaBanca? Suplente)> ConferirComposicaoAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, Entrada entrada, CancellationToken cancellationToken)
    {
        if (entrada.Pessoa is null || !PeriodoDaSubstituicao.EhValido(comando.Dados.Inicio, comando.Dados.Fim)) { return (SemPessoaOuPeriodo(comando, composicao), null); }
        PeriodoDaSubstituicao periodo = PeriodoDaSubstituicao.Criar(comando.Dados.Inicio, comando.Dados.Fim);
        Result<DesignacaoNaBanca> suplente = composicao.IncluirSuplenteDaPortaria(entrada.Pessoa, periodo, entrada.Ato, (autoria.Autora(), entrada.Instante));
        Contexto? paralelas = await ParalelasAsync(comando, entrada, periodo, cancellationToken).ConfigureAwait(false);
        return suplente.IsFailure ? (ConferirSemInclusao(comando, composicao, (entrada, periodo, paralelas), suplente.Errors), null) :
            (ConferirComInclusao(comando, composicao, (entrada, suplente.Value!, paralelas)), suplente.Value);
    }

    private static List<FieldError> SemPessoaOuPeriodo(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao) =>
        [.. SubstituicoesDaBanca.ConferirPeriodoEMotivo(comando.Dados.Inicio, comando.Dados.Fim, comando.Dados.Motivo),
            .. composicao.ConferirSubstituida(comando.SubstituidaId)];

    private Task<Contexto?> ParalelasAsync(RegistrarSubstituicaoNaBancaCommand comando, Entrada entrada, PeriodoDaSubstituicao periodo,
        CancellationToken cancellationToken) =>
        entrada.Publicadas is null || entrada.Banca is null ? Task.FromResult<Contexto?>(null) :
            leitura.AtuacoesDaSubstitutaAsync(comando.ProcessoId, entrada.Publicadas, comando.BancaId, (entrada.Pessoa!, periodo), cancellationToken);

    private static List<FieldError> ConferirComInclusao(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao,
        (Entrada Entrada, DesignacaoNaBanca Suplente, Contexto? Paralelas) incluida)
    {
        List<FieldError> erros = [.. Excesso(incluida.Entrada, composicao.ConjuntoEm(incluida.Entrada.Instante))];
        Result<PeriodoDaSubstituicao> conferencia = composicao.ConferirSubstituicao(comando.SubstituidaId, incluida.Suplente.Id,
            comando.Dados.Inicio, comando.Dados.Fim, comando.Dados.Motivo, incluida.Paralelas);
        erros.AddRange(conferencia.IsFailure ? SemIdProvisorio(conferencia.Errors) : []);
        return erros;
    }

    private List<FieldError> ConferirSemInclusao(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao,
        (Entrada Entrada, PeriodoDaSubstituicao Periodo, Contexto? Paralelas) conferida, IReadOnlyList<FieldError> recusasDaInclusao)
    {
        DesignacaoNaBanca substituto = SuplenteSomenteParaConferir(comando, conferida.Entrada, conferida.Periodo);
        Result<PeriodoDaSubstituicao> conferencia = composicao.ConferirSubstitutaAvulsa(comando.SubstituidaId, substituto,
            (comando.Dados.Inicio, comando.Dados.Fim, comando.Dados.Motivo), conferida.Paralelas);
        return [.. recusasDaInclusao, .. Excesso(conferida.Entrada, [.. composicao.ConjuntoEm(conferida.Entrada.Instante), substituto]),
            .. conferencia.IsFailure ? SemIdProvisorio(conferencia.Errors) : []];
    }

    private static IEnumerable<FieldError> SemIdProvisorio(IEnumerable<FieldError> erros) =>
        erros.Select(e => e.Error.Code == ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice
            ? new FieldError(e.Field, ComposicaoDaBancaErrors.SubstitutaNaoEVice()) : e);

    private DesignacaoNaBanca SuplenteSomenteParaConferir(RegistrarSubstituicaoNaBancaCommand comando, Entrada entrada, PeriodoDaSubstituicao periodo)
    {
        DesignacaoNaBanca suplente = DesignacaoNaBanca.Criar(comando.BancaId, entrada.Pessoa!, TitularidadeNaBanca.Suplente,
            FuncaoNaBanca.Integrante, periodo.Inicio, periodo.Fim);
        suplente.Designar(entrada.Ato.PortariaId, entrada.Ato.VersaoConfiguracaoId, autoria.Autora(), entrada.Instante);
        return suplente;
    }

    private static IEnumerable<FieldError> Excesso(Entrada entrada, IReadOnlyCollection<DesignacaoNaBanca> conjunto) =>
        entrada.Banca is null ? [] : ConferenciaDaComposicaoDeclarada.SuplentesAcima(entrada.Banca.Composicao!, conjunto) is { } excesso ? [excesso] : [];

    private async Task<Result<Preparada>> FinalizarAsync(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao,
        (DesignacaoNaBanca Suplente, Entrada Entrada) conferida, CancellationToken cancellationToken)
    {
        TextoSensivelCifrado motivo = await cifrador.CifrarAsync(TextoSensivel.Criar(comando.Dados.Motivo), cancellationToken).ConfigureAwait(false);
        Result<SubstituicaoNaBanca> substituicao = composicao.RegistrarSubstituicao(comando.SubstituidaId, conferida.Suplente.Id,
            PeriodoDaSubstituicao.Criar(comando.Dados.Inicio, comando.Dados.Fim), autoria.Autora(), motivo, conferida.Entrada.Instante);
        if (substituicao.IsFailure) { return Result<Preparada>.ValidationFailure(substituicao.Errors); }
        Guid portariaId = await repositorio.GarantirPortariaAsync(conferida.Entrada.Portaria!, conferida.Entrada.Instante, cancellationToken).ConfigureAwait(false);
        return portariaId == conferida.Entrada.Portaria!.Id ? Result<Preparada>.Success(new(conferida.Suplente, substituicao.Value!)) :
            Result<Preparada>.Failure(ComposicaoDaBancaErrors.ConflitoDeConcorrencia());
    }
}
