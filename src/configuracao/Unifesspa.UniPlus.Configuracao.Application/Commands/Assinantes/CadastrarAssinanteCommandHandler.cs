namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using System.Security.Cryptography;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Cadastra a pessoa na unidade da rota. As recusas de declaração se somam por família (identidade, contato, unidade) e
/// só um pedido válido confere o CPF repetido, que responde sem nenhum dado de quem consta. O endpoint exige chave de
/// idempotência, então o conflito de gravação vira recusa em vez de propagar (ADR-0119).
/// </summary>
public static class CadastrarAssinanteCommandHandler
{
    public static async Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        CadastrarAssinanteCommand command, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(convite);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        UnidadeView? unidade = await convite.UnidadeAtivaAsync(command.UnidadeId, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. DeclaracaoDoCadastroDeAssinante.Conferir(command.Nome, command.Cpf, command.Email, command.Telefone).Recusas, .. RecusaDaUnidade(unidade)];
        return recusas.Length > 0
            ? AcaoSobreAssinante.Recusada(recusas)
            : await CadastrarAsync(command, unidade!, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // A referência é a credencial do convite: 16 bytes do gerador criptográfico, sem relação com o instante.
    private static Guid ReferenciaAleatoria() => new(RandomNumberGenerator.GetBytes(16));

    private static IEnumerable<FieldError> RecusaDaUnidade(UnidadeView? unidade) =>
        unidade is null ? [RecusasDoCadastroDeAssinantes.UnidadeNaoAtiva("unidadeId")] : [];

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> CadastrarAsync(
        CadastrarAssinanteCommand command, UnidadeView unidade, IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        DeclaracaoDoCadastroDeAssinante declaracao = DeclaracaoDoCadastroDeAssinante.Conferir(command.Nome, command.Cpf, command.Email, command.Telefone);
        if (await repositorio.ExisteCpfAsync(declaracao.Cpf!, cancellationToken).ConfigureAwait(false))
        {
            return (Result<AssinanteDto>.Failure(RecusasDoCadastroDeAssinantes.CpfJaCadastrado), []);
        }

        Result<PessoaCadastradaParaAssinar> cadastro = PessoaCadastradaParaAssinar.Cadastrar(
            command.Nome, declaracao.Cpf!, declaracao.Email!, declaracao.Telefone!, unidade.Id, ReferenciaAleatoria());
        return cadastro.IsFailure
            ? AcaoSobreAssinante.Recusada(cadastro.Errors)
            : await GravarAsync(cadastro.Value!, unidade, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> GravarAsync(
        PessoaCadastradaParaAssinar pessoa, UnidadeView unidade, IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        EnviarEmail aviso = await convite.PrepararAsync(pessoa, unidade, cancellationToken).ConfigureAwait(false);
        await repositorio.AdicionarAsync(pessoa, cancellationToken).ConfigureAwait(false);
        return await SalvarAsync(pessoa, aviso, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> SalvarAsync(
        PessoaCadastradaParaAssinar pessoa, EnviarEmail aviso, ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return (Result<AssinanteDto>.Success(pessoa.ToDto()), await convite.EntregarAsync(aviso, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception ex) when (RecusaDaGravacao(ex) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return (Result<AssinanteDto>.Failure(recusa), []);
        }
    }

    // A violação é reconhecida pelo nome da restrição, e a exceção do banco, que traz o valor da chave, não segue adiante.
    private static DomainError? RecusaDaGravacao(Exception ex) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(ex) == RestricoesDoBanco.CadastroDeAssinantesCpfAtivos
            ? RecusasDoCadastroDeAssinantes.CpfJaCadastrado
            : OptimisticConcurrencyViolation.Is(ex) ? RecusasDoCadastroDeAssinantes.ConflitoDeConcorrencia : null;
}
