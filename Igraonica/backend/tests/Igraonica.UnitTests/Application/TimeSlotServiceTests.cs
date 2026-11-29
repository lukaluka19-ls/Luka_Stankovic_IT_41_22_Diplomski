using FluentAssertions;
using Igraonica.Application.Abstractions;
using Igraonica.Application.Services;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Igraonica.UnitTests.Helpers;
using NSubstitute;
using Xunit;

namespace Igraonica.UnitTests.Application;

public class TimeSlotServiceTests
{
    private readonly ITimeSlotRepository _repository = Substitute.For<ITimeSlotRepository>();
    private readonly IAuditLogRepository _auditLog = Substitute.For<IAuditLogRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly TimeSlotService _sut;

    public TimeSlotServiceTests()
    {
        _sut = new TimeSlotService(_repository, _auditLog, _unitOfWork,
            new FakeDateTimeProvider(DateTimeOffset.UtcNow), _currentUser);
    }

    [Fact]
    public async Task Termin_se_moze_iskljuciti_i_ponovo_ukljuciti()
    {
        var slot = TestFactory.CreateTimeSlot();
        _repository.GetByIdAsync(slot.Id, Arg.Any<CancellationToken>()).Returns(slot);

        var off = await _sut.SetActiveAsync(slot.Id, false, CancellationToken.None);
        off.IsActive.Should().BeFalse();

        var on = await _sut.SetActiveAsync(slot.Id, true, CancellationToken.None);
        on.IsActive.Should().BeTrue();

        await _auditLog.Received(2).AddAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nepostojeci_termin_vraca_gresku()
    {
        var akcija = () => _sut.SetActiveAsync(Guid.NewGuid(), false, CancellationToken.None);

        await akcija.Should().ThrowAsync<EntityNotFoundException>();
    }
}
